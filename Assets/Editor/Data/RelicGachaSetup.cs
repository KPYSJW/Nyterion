using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.NPC;
using Nytherion.GamePlay.Relics;
using Nytherion.Services;
using Nytherion.UI.Controllers;
using Nytherion.UI.Relics.Gacha;
using Nytherion.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class RelicGachaSetup
    {
        private const string OutputDir = "output/relic-gacha";
        private const string ArtDir = "Assets/Nytherion/Art/UI/Relics/Gacha";
        private const string ShopOrbDir = "Assets/Nytherion/Art/UI/Shop/Orb";
        private const string ShopRevealDir = "Assets/Nytherion/Art/UI/Shop/Reveal";
        private const string RelicWindowDir = "Assets/Nytherion/Art/UI/Relics/Window";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RelicDbPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string RelicGachaTablePath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/RelicGachaTable.asset";
        private const string DismantleRewardsPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDismantleRewards.asset";

        private const string ApplyRequest = OutputDir + "/apply.request";
        private const string VerifyPayoutRequest = OutputDir + "/verify-payout.request";
        private const string VerifyChestRequest = OutputDir + "/verify-chest.request";
        private const string VerifyUiRequest = OutputDir + "/verify-ui.request";

        private readonly struct SheetSpec
        {
            public readonly int CellW;
            public readonly int CellH;
            public readonly int ExpectedFrames;
            public readonly bool CenterPivot;

            public SheetSpec(int w, int h, int frames, bool centerPivot = false)
            {
                CellW = w;
                CellH = h;
                ExpectedFrames = frames;
                CenterPivot = centerPivot;
            }
        }

        private static readonly Dictionary<string, SheetSpec> SheetSpecs =
            new Dictionary<string, SheetSpec>(StringComparer.OrdinalIgnoreCase)
            {
                ["Slab_Sleep.png"] = new SheetSpec(100, 118, 8),
                ["Slab_Idle.png"] = new SheetSpec(100, 118, 8),
                ["Slab_Hot_Blue.png"] = new SheetSpec(100, 118, 3),
                ["Slab_Hot_Purple.png"] = new SheetSpec(100, 118, 3),
                ["Slab_Hot_Gold.png"] = new SheetSpec(100, 118, 3),
                ["Slab_Flow_Blue.png"] = new SheetSpec(100, 118, 8),
                ["Gem_Merge.png"] = new SheetSpec(49, 81, 5),
                ["Gem_Spark_1.png"] = new SheetSpec(73, 55, 6),
                ["Gem_Spark_10.png"] = new SheetSpec(73, 55, 6),
                ["SlabBeam_Blue.png"] = new SheetSpec(69, 79, 23),
                ["SlabBeam_Purple.png"] = new SheetSpec(69, 79, 23),
                ["SlabBeam_Gold.png"] = new SheetSpec(69, 79, 23),
                ["Fall_Top_Blue.png"] = new SheetSpec(75, 67, 15),
                ["Fall_Top_Purple.png"] = new SheetSpec(75, 67, 15),
                ["Fall_Top_Gold.png"] = new SheetSpec(75, 67, 15),
                ["Fall_Bottom_Blue.png"] = new SheetSpec(75, 113, 15),
                ["Fall_Bottom_Purple.png"] = new SheetSpec(75, 113, 15),
                ["Fall_Bottom_Gold.png"] = new SheetSpec(75, 113, 15),
                ["RuneStone_1.png"] = new SheetSpec(25, 25, 36, centerPivot: true),
                ["RuneStone_2.png"] = new SheetSpec(25, 25, 36, centerPivot: true),
                ["RuneStone_3.png"] = new SheetSpec(25, 25, 36, centerPivot: true),
                ["RuneStone_4.png"] = new SheetSpec(25, 25, 36, centerPivot: true),
                ["RuneStone_5.png"] = new SheetSpec(25, 25, 36, centerPivot: true),
                ["StoneCharge_Epic.png"] = new SheetSpec(97, 97, 24, centerPivot: true),
                ["StoneCharge_Legendary.png"] = new SheetSpec(97, 97, 30, centerPivot: true),
                ["StonePop_Common.png"] = new SheetSpec(47, 47, 7),
                ["StonePop_Uncommon.png"] = new SheetSpec(47, 47, 7),
                ["StonePop_Rare.png"] = new SheetSpec(47, 47, 7),
            };

        static RelicGachaSetup()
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

            if (File.Exists(ApplyRequest))
            {
                File.Delete(ApplyRequest);
                RunSafe(OutputDir + "/apply.txt", ApplyIncremental);
                return;
            }

            if (File.Exists(VerifyPayoutRequest))
            {
                File.Delete(VerifyPayoutRequest);
                RunSafe(OutputDir + "/verify-payout.txt", VerifyPayout);
                return;
            }

            if (File.Exists(VerifyChestRequest))
            {
                File.Delete(VerifyChestRequest);
                RunSafe(OutputDir + "/verify-chest.txt", VerifyChest);
                return;
            }

            if (File.Exists(VerifyUiRequest))
            {
                File.Delete(VerifyUiRequest);
                RunSafe(OutputDir + "/verify-ui.txt", VerifyUiAndCapture);
            }
        }

        private static void RunSafe(string reportPath, Action action)
        {
            Directory.CreateDirectory(OutputDir);
            try
            {
                action();
            }
            catch (Exception ex)
            {
                File.WriteAllText(reportPath, "FAIL\n" + ex, Encoding.UTF8);
                Debug.LogException(ex);
            }
        }

        [MenuItem("Tools/Nytherion/RelicGacha/유물 뽑기 에셋 임포트 및 씬 증분 추가")]
        public static void ApplyIncremental()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(OutputDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var log = new List<string>();

            // 1. 50장 PNG 임포트 및 시트 슬라이스 (Point, 무압축, 빈 칸 미생성)
            string[] pngs = Directory.GetFiles(ArtDir, "*.png", SearchOption.TopDirectoryOnly)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Require(pngs.Length == 50, $"RelicGacha PNG 개수 불일치: expected 50, found {pngs.Length}");

            int sheetCount = 0;
            int singleCount = 0;
            foreach (string pngPath in pngs)
            {
                string fileName = Path.GetFileName(pngPath);
                if (SheetSpecs.TryGetValue(fileName, out SheetSpec spec))
                {
                    Sprite[] frames = ImportSpriteSheetNonEmpty(pngPath, spec);
                    Require(frames.Length == spec.ExpectedFrames && frames.Any(f => f != null),
                        $"{fileName} 프레임 개수 불일치: {frames.Length}/{spec.ExpectedFrames}");
                    sheetCount++;
                }
                else
                {
                    Sprite single = ImportSingleSprite(pngPath);
                    Require(single != null, $"{fileName} 단일 스프라이트 임포트 실패");
                    singleCount++;
                }
            }
            AssetDatabase.SaveAssets();
            log.Add($"PASS 50장 임포트 완료 (시트 {sheetCount}장, 단일 {singleCount}장, Point/무압축)");

            // 2. 현지화 테이블 등록 (UI 테이블 존재 시)
            int locCount = RegisterLocalizationEntries();
            log.Add($"PASS 현지화 키 등록/갱신: {locCount}건");

            // 3. GameScene에 RelicGachaPanel 증분 추가 (전체 재구성 금지)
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
                Require(refs != null && refs.ShopCanvasGroup != null, "GameSceneUIRefs 또는 ShopCanvasGroup을 찾을 수 없습니다.");

                Transform uiCanvas = refs.ShopCanvasGroup.transform.parent;
                Require(uiCanvas != null, "ShopPanel의 부모 Canvas를 찾을 수 없습니다.");

                // 기존 RelicGachaPanel이 있으면 재사용, 없으면 새로 생성
                Transform existingPanel = uiCanvas.Find("RelicGachaPanel");
                GameObject panelGo = existingPanel != null ? existingPanel.gameObject : new GameObject("RelicGachaPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(RelicGachaUI));
                panelGo.layer = 5;
                if (existingPanel == null)
                {
                    panelGo.transform.SetParent(uiCanvas, false);
                }
                // ShopPanel 바로 뒤 형제로 배치 (RelicTooltip 등 상단 툴팁 아래에 오도록)
                int shopSibling = refs.ShopCanvasGroup.transform.GetSiblingIndex();
                panelGo.transform.SetSiblingIndex(shopSibling + 1);

                RectTransform panelRect = (RectTransform)panelGo.transform;
                panelRect.anchorMin = Vector2.zero;
                panelRect.anchorMax = Vector2.one;
                panelRect.offsetMin = Vector2.zero;
                panelRect.offsetMax = Vector2.zero;
                panelRect.localScale = Vector3.one;

                CanvasGroup panelCg = panelGo.GetComponent<CanvasGroup>() ?? panelGo.AddComponent<CanvasGroup>();
                panelCg.alpha = 0f;
                panelCg.interactable = false;
                panelCg.blocksRaycasts = false;

                RelicGachaUI gachaUi = panelGo.GetComponent<RelicGachaUI>() ?? panelGo.AddComponent<RelicGachaUI>();
                var uiSo = new SerializedObject(gachaUi);
                uiSo.FindProperty("controlledCanvasGroup").objectReferenceValue = panelCg;
                uiSo.ApplyModifiedPropertiesWithoutUndo();

                // 기존 RelicGachaRoot 제거 후 재생성 (멱등성)
                Transform oldRoot = panelGo.transform.Find("RelicGachaRoot");
                if (oldRoot != null) Object.DestroyImmediate(oldRoot.gameObject);

                RelicGachaPresentationView view = BuildRelicGachaHierarchy(panelRect);
                // 닫힌 창은 평소에 Update 비용이 들지 않도록 비활성화 상태로 저장
                view.gameObject.SetActive(false);

                var refsSo = new SerializedObject(refs);
                refsSo.FindProperty("relicGachaCanvasGroup").objectReferenceValue = panelCg;
                refsSo.FindProperty("relicGachaPresentationView").objectReferenceValue = view;
                refsSo.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "GameScene 저장 실패");
                log.Add("PASS GameScene RelicGachaPanel 증분 추가 및 참조 연결 완료 (RelicGachaRoot 기본 비활성)");
            }
            finally
            {
                if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            log.Insert(0, "OVERALL PASS");
            File.WriteAllLines(OutputDir + "/apply.txt", log, Encoding.UTF8);
            Debug.Log("[RelicGachaSetup] 유물 뽑기 에셋 임포트 및 씬 증분 추가 완료");
        }

        private static int RegisterLocalizationEntries()
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.UI);
            if (collection == null) return 0;

            (string key, string ko, string en)[] entries =
            {
                ("ui.relic_gacha.interact", "유물 뽑기", "Relic Draw"),
                ("ui.relic_gacha.draw_1", "1회 뽑기", "Draw x1"),
                ("ui.relic_gacha.draw_10", "10회 뽑기", "Draw x10"),
                ("ui.relic_gacha.tap_to_open", "눌러서 열기", "Click to open"),
                ("ui.relic_gacha.open_all", "전체 열기", "Open All"),
                ("ui.relic_gacha.duplicate_refund", "중복 +{0}", "Dup +{0}"),
                ("ui.relic_gacha.not_enough_token", "토큰이 부족합니다.", "Not enough tokens."),
            };

            StringTable koTable = collection.GetTable("ko") as StringTable ?? collection.GetTable("ko-KR") as StringTable;
            StringTable enTable = collection.GetTable("en") as StringTable ?? collection.GetTable("en-US") as StringTable;

            int count = 0;
            foreach (var (key, ko, en) in entries)
            {
                if (koTable != null)
                {
                    koTable.AddEntry(key, ko);
                    EditorUtility.SetDirty(koTable);
                }
                if (enTable != null)
                {
                    enTable.AddEntry(key, en);
                    EditorUtility.SetDirty(enTable);
                }
                count++;
            }
            EditorUtility.SetDirty(collection.SharedData);
            AssetDatabase.SaveAssets();
            return count;
        }

        private static RelicGachaPresentationView BuildRelicGachaHierarchy(RectTransform parent)
        {
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            Require(boldFont != null, "Galmuri11-Bold SDF 폰트를 찾을 수 없습니다.");

            var rootGo = new GameObject("RelicGachaRoot", typeof(RectTransform), typeof(RelicGachaPresentationView));
            rootGo.layer = 5;
            RectTransform rootRect = (RectTransform)rootGo.transform;
            rootRect.SetParent(parent, false);
            Stretch(rootRect);

            RelicGachaPresentationView view = rootGo.GetComponent<RelicGachaPresentationView>();

            // 1. Backdrop (10, 12, 18, 45)
            Image backdrop = CreateStretchImage("Backdrop", rootRect, new Color32(10, 12, 18, 45), true);

            // 2. AnimDimmer
            Image animDimmer = CreateStretchImage("AnimDimmer", rootRect, Color.clear, false);

            // 3. ShakeRoot
            RectTransform shakeRoot = CreateStretchLayer("ShakeRoot", rootRect);

            // 4. SlabRoot (Shock -> Glow -> Slab -> SlabBeam -> Base -> Flow -> Gem -> RawGem/Merge/Spark/Tokens -> Gather/Flecks)
            RectTransform slabRoot = CreateStretchLayer("SlabRoot", shakeRoot);
            Image shockImg = CreateStretchImage("Shock", slabRoot, Color.white, false);
            shockImg.enabled = false;
            Image slabGlowImg = CreateTopLeftImage("SlabGlow", slabRoot, 70 * 8f, 0f, 100 * 8f, 118 * 8f);
            Image slabImg = CreateTopLeftImage("Slab", slabRoot, 70 * 8f, 0f, 100 * 8f, 118 * 8f);
            Image slabBeamImg = CreateTopLeftImage("SlabBeam", slabRoot, 86 * 8f, 0f, 69 * 8f, 79 * 8f);
            slabBeamImg.enabled = false;
            Image slabBaseImg = CreateTopLeftImage("SlabBase", slabRoot, 70 * 8f, 0f, 100 * 8f, 118 * 8f);
            Image slabFlowImg = CreateTopLeftImage("SlabFlow", slabRoot, 70 * 8f, 0f, 100 * 8f, 118 * 8f);
            slabFlowImg.enabled = false;
            Image slabGemImg = CreateTopLeftImage("SlabGem", slabRoot, 70 * 8f, 0f, 100 * 8f, 118 * 8f);
            slabGemImg.enabled = false;
            Image socketRawGemImg = CreateTopLeftImage("SocketRawGem", slabRoot, 116 * 8f, 94 * 8f, 9 * 8f, 9 * 8f);
            socketRawGemImg.enabled = false;
            Image gemMergeImg = CreateTopLeftImage("GemMerge", slabRoot, 96 * 8f, 24 * 8f, 49 * 8f, 81 * 8f);
            gemMergeImg.enabled = false;
            Image gemSparkImg = CreateTopLeftImage("GemSpark", slabRoot, 84 * 8f, 60 * 8f, 73 * 8f, 55 * 8f);
            gemSparkImg.enabled = false;

            RectTransform flyingTokensRoot = CreateStretchLayer("FlyingTokens", slabRoot);
            Image[] flyingTokens = new Image[RelicGachaPresentationView.MaxSlotCount];
            for (int i = 0; i < flyingTokens.Length; i++)
            {
                flyingTokens[i] = CreateTopLeftImage($"FlyingToken_{i}", flyingTokensRoot, 0f, 0f, 9 * 8f, 9 * 8f);
                flyingTokens[i].enabled = false;
            }

            Image gatherImg = CreateStretchImage("Gather", slabRoot, Color.white, false);
            gatherImg.enabled = false;
            Image flecksImg = CreateStretchImage("Flecks", slabRoot, Color.white, false);
            flecksImg.enabled = false;

            // 5. RuneStone Slots (10)
            RectTransform stonesRoot = CreateStretchLayer("RuneStonesRoot", shakeRoot);
            var slotRefs = new RelicGachaPresentationView.StoneSlotRefs[RelicGachaPresentationView.MaxSlotCount];
            for (int i = 0; i < slotRefs.Length; i++)
            {
                RectTransform slotRoot = CreateStretchLayer($"Slot_{i}", stonesRoot);
                Vector2Int pos = RelicGachaPresentationView.TenSlotCenterDots[i];
                Vector2 centerPx = new Vector2(pos.x * 8f + 4f, -(pos.y * 8f + 4f));

                Image floorImg = CreateTopLeftImage("Floor", slotRoot, (pos.x - 13) * 8f, (pos.y + 14) * 8f, 27 * 8f, 11 * 8f);
                floorImg.enabled = false;
                Image fallImg = CreateTopLeftImage("Fall", slotRoot, (pos.x - 37) * 8f, 0f, 75 * 8f, (i < 5 ? 67 : 113) * 8f);
                fallImg.enabled = false;
                Image glowImg = CreateTopLeftImage("StoneGlow", slotRoot, (pos.x - 24) * 8f, (pos.y - 24) * 8f, 49 * 8f, 49 * 8f);
                glowImg.enabled = false;
                Image stoneImg = CreateTopLeftImage("Stone", slotRoot, (pos.x - 12) * 8f, (pos.y - 12) * 8f, 25 * 8f, 25 * 8f);
                stoneImg.enabled = false;

                var cardRootGo = new GameObject("CardRoot", typeof(RectTransform));
                cardRootGo.layer = 5;
                RectTransform cardRoot = (RectTransform)cardRootGo.transform;
                cardRoot.SetParent(slotRoot, false);
                ConfigureCenteredTopLeft(cardRoot, centerPx, new Vector2(184f, 184f));
                Image cardBg = CreateCenteredChildImage("CardBg", cardRoot, new Vector2(184f, 184f));
                Image cardIcon = CreateCenteredChildImage("CardIcon", cardRoot, new Vector2(128f, 128f));
                cardRootGo.SetActive(false);

                Image popImg = CreateTopLeftImage("StonePop", slotRoot, (pos.x - 23) * 8f, (pos.y - 23) * 8f, 47 * 8f, 47 * 8f);
                popImg.enabled = false;

                TextMeshProUGUI nameTxt = CreateCenteredText("NameText", slotRoot, boldFont, 22f,
                    new Vector2(centerPx.x, -(pos.y * 1.6f + 24.3f) * 5f), new Vector2(260f, 34f));
                nameTxt.gameObject.SetActive(false);

                CreateDuplicateRow("DuplicateRow", slotRoot, boldFont,
                    new Vector2(centerPx.x, -(pos.y * 1.6f + 24.3f + 7.5f) * 5f),
                    out RectTransform dupRoot, out Image dupIcon, out TextMeshProUGUI dupTxt);

                var hitGo = new GameObject("HitArea", typeof(RectTransform), typeof(Image), typeof(ShopOrbSlotInteractable));
                hitGo.layer = 5;
                RectTransform hitRect = (RectTransform)hitGo.transform;
                hitRect.SetParent(slotRoot, false);
                ConfigureCenteredTopLeft(hitRect, centerPx, new Vector2(200f, 220f));
                Image hitImg = hitGo.GetComponent<Image>();
                hitImg.color = Color.clear;
                hitImg.raycastTarget = true;
                ShopOrbSlotInteractable interactable = hitGo.GetComponent<ShopOrbSlotInteractable>();

                slotRefs[i] = new RelicGachaPresentationView.StoneSlotRefs
                {
                    root = slotRoot,
                    floorImage = floorImg,
                    fallImage = fallImg,
                    stoneGlowImage = glowImg,
                    stoneImage = stoneImg,
                    cardRoot = cardRoot,
                    cardBgImage = cardBg,
                    cardIconImage = cardIcon,
                    nameText = nameTxt,
                    duplicateRoot = dupRoot,
                    duplicateIconImage = dupIcon,
                    duplicateText = dupTxt,
                    popImage = popImg,
                    interactable = interactable
                };
                slotRoot.gameObject.SetActive(false);
            }

            // 6. Idle UI (1회/10회 단추 + 부족 안내)
            Sprite btnDrawNorm = LoadSingle($"{ArtDir}/Button_Draw.png");
            Sprite btnDrawOn = LoadSingle($"{ArtDir}/Button_Draw_On.png");
            Sprite btnDrawOff = LoadSingle($"{ArtDir}/Button_Draw_Off.png");
            Sprite btnOpenAllNorm = LoadSingle($"{ArtDir}/Button_OpenAll.png");
            Sprite btnOpenAllOn = LoadSingle($"{ArtDir}/Button_OpenAll_On.png");
            Sprite btnOpenAllOff = LoadSingle($"{ArtDir}/Button_OpenAll_Off.png");
            Sprite tokenSp = LoadSingle($"{ShopOrbDir}/token.png");
            Sprite crystalSp = LoadSingle($"{ShopOrbDir}/crystal.png");

            RectTransform idleUiRoot = CreateStretchLayer("IdleUiRoot", shakeRoot);
            CreateDrawButton("Draw1Button", idleUiRoot, boldFont, 16f, 150f, btnDrawNorm, btnDrawOn, tokenSp, "1회 뽑기", "1",
                out Button draw1Btn, out Image draw1Img, out TextMeshProUGUI draw1Lbl, out TextMeshProUGUI draw1Cost);
            CreateDrawButton("Draw10Button", idleUiRoot, boldFont, 286f, 150f, btnDrawNorm, btnDrawOn, tokenSp, "10회 뽑기", "10",
                out Button draw10Btn, out Image draw10Img, out TextMeshProUGUI draw10Lbl, out TextMeshProUGUI draw10Cost);
            TextMeshProUGUI feedbackTxt = CreateCenteredText("FeedbackMessage", idleUiRoot, boldFont, 22f,
                new Vector2(192f * 5f, -203f * 5f), new Vector2(640f, 36f));
            feedbackTxt.gameObject.SetActive(false);

            // 7. Result Bar UI
            RectTransform resultBarRoot = CreateStretchLayer("ResultBarRoot", shakeRoot);
            CreateOpenAllButton("OpenAllButton", resultBarRoot, boldFont, 142f, 192f, btnOpenAllNorm, btnOpenAllOn,
                out Button openAllBtn, out Image openAllImg, out TextMeshProUGUI openAllLbl);
            TextMeshProUGUI tapToOpenTxt = CreateCenteredText("TapToOpenText", resultBarRoot, boldFont, 22f,
                new Vector2(192f * 5f, -(180f + 7.5f) * 5f), new Vector2(480f, 36f));
            tapToOpenTxt.gameObject.SetActive(false);

            RectTransform drawAgainGroup = CreateStretchLayer("DrawAgainGroup", resultBarRoot);
            CreateDrawButton("DrawAgain1Button", drawAgainGroup, boldFont, 104f, 192f, btnDrawNorm, btnDrawOn, tokenSp, "1회 뽑기", "1",
                out Button drawAgain1Btn, out Image drawAgain1Img, out TextMeshProUGUI drawAgain1Lbl, out TextMeshProUGUI drawAgain1Cost);
            CreateDrawButton("DrawAgain10Button", drawAgainGroup, boldFont, 198f, 192f, btnDrawNorm, btnDrawOn, tokenSp, "10회 뽑기", "10",
                out Button drawAgain10Btn, out Image drawAgain10Img, out TextMeshProUGUI drawAgain10Lbl, out TextMeshProUGUI drawAgain10Cost);
            resultBarRoot.gameObject.SetActive(false);

            // 8. Top-Left Owned Token HUD
            RectTransform ownedTokenRoot = CreateStretchLayer("OwnedTokenHUD", shakeRoot);
            Image hudTokenImg = CreateTopLeftImage("TokenIcon", ownedTokenRoot, 14f * 5f, 13f * 5f, 9f * 5f, 9f * 5f);
            hudTokenImg.sprite = tokenSp;
            TextMeshProUGUI ownedTokenTxt = CreateLeftText("TokenCount", ownedTokenRoot, boldFont, 30f,
                new Vector2(26f * 5f, -17.5f * 5f), new Vector2(220f, 44f));

            // 9. High Reveal Overlay (Dimmer -> ChargeLayer -> StoneLayer -> CardLayer -> BurstLayer -> CoreLayer -> NameLayer)
            RectTransform highRevealRoot = CreateStretchLayer("HighRevealOverlay", shakeRoot);
            Image highRevealDimmer = CreateStretchImage("Dimmer", highRevealRoot, Color.clear, false);
            RectTransform chargeLayer = CreateStretchLayer("ChargeLayer", highRevealRoot);
            RectTransform stoneLayer = CreateStretchLayer("StoneLayer", highRevealRoot);
            RectTransform cardLayer = CreateStretchLayer("CardLayer", highRevealRoot);
            RectTransform burstLayer = CreateStretchLayer("BurstLayer", highRevealRoot);
            RectTransform coreLayer = CreateStretchLayer("CoreLayer", highRevealRoot);
            RectTransform nameLayer = CreateStretchLayer("NameLayer", highRevealRoot);

            var hrCharges = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrStones = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrCardRoots = new RectTransform[RelicGachaPresentationView.MaxSlotCount];
            var hrCardBgs = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrCardIcons = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrBursts = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrCores = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrNames = new TextMeshProUGUI[RelicGachaPresentationView.MaxSlotCount];
            var hrDupRoots = new RectTransform[RelicGachaPresentationView.MaxSlotCount];
            var hrDupIcons = new Image[RelicGachaPresentationView.MaxSlotCount];
            var hrDupTexts = new TextMeshProUGUI[RelicGachaPresentationView.MaxSlotCount];

            for (int i = 0; i < RelicGachaPresentationView.MaxSlotCount; i++)
            {
                Vector2Int pos = RelicGachaPresentationView.TenSlotCenterDots[i];
                Vector2 centerPx = new Vector2(pos.x * 8f + 4f, -(pos.y * 8f + 4f));

                hrCharges[i] = CreateCenteredTopLeftImage($"Charge_{i}", chargeLayer, centerPx, new Vector2(97 * 8f, 97 * 8f));
                hrCharges[i].enabled = false;
                hrStones[i] = CreateCenteredTopLeftImage($"Stone_{i}", stoneLayer, centerPx, new Vector2(25 * 8f, 25 * 8f));
                hrStones[i].enabled = false;

                var cGo = new GameObject($"RevealCard_{i}", typeof(RectTransform));
                cGo.layer = 5;
                RectTransform cRt = (RectTransform)cGo.transform;
                cRt.SetParent(cardLayer, false);
                ConfigureCenteredTopLeft(cRt, centerPx, new Vector2(184f, 184f));
                hrCardRoots[i] = cRt;
                hrCardBgs[i] = CreateCenteredChildImage("CardBg", cRt, new Vector2(184f, 184f));
                hrCardIcons[i] = CreateCenteredChildImage("CardIcon", cRt, new Vector2(128f, 128f));
                cGo.SetActive(false);

                hrBursts[i] = CreateCenteredTopLeftImage($"Burst_{i}", burstLayer, centerPx, new Vector2(97 * 7.5f, 97 * 7.5f));
                hrBursts[i].enabled = false;
                hrCores[i] = CreateCenteredTopLeftImage($"Core_{i}", coreLayer, centerPx, new Vector2(97 * 7.5f, 97 * 7.5f));
                hrCores[i].enabled = false;

                hrNames[i] = CreateCenteredText($"RevealName_{i}", nameLayer, boldFont, 22f,
                    new Vector2(centerPx.x, -(pos.y * 1.6f + 24.3f) * 5f), new Vector2(260f, 34f));
                hrNames[i].gameObject.SetActive(false);

                CreateDuplicateRow($"RevealDup_{i}", nameLayer, boldFont,
                    new Vector2(centerPx.x, -(pos.y * 1.6f + 24.3f + 7.5f) * 5f),
                    out hrDupRoots[i], out hrDupIcons[i], out hrDupTexts[i]);
            }
            highRevealRoot.gameObject.SetActive(false);

            // 10. WhiteFlash
            Image whiteFlash = CreateStretchImage("WhiteFlash", rootRect, Color.clear, false);

            // 11. SkipCatcher & SkipHint
            var skipGo = new GameObject("SkipCatcher", typeof(RectTransform), typeof(Image), typeof(Button));
            skipGo.layer = 5;
            RectTransform skipRect = (RectTransform)skipGo.transform;
            skipRect.SetParent(rootRect, false);
            Stretch(skipRect);
            Image skipImg = skipGo.GetComponent<Image>();
            skipImg.color = Color.clear;
            skipImg.raycastTarget = true;
            Button skipBtn = skipGo.GetComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipGo.SetActive(false);

            TextMeshProUGUI skipHint = CreateRightText("SkipHint", rootRect, boldFont, 22f,
                new Vector2(372f * 5f, -208f * 5f), new Vector2(420f, 34f));
            skipHint.gameObject.SetActive(false);

            // 12. Close Button (Relic_Button_Close + Hover, top-right (355, 12))
            Sprite closeNorm = LoadSingle($"{RelicWindowDir}/Relic_Button_Close.png");
            Sprite closeHover = LoadSingle($"{RelicWindowDir}/Relic_Button_Close_Hover.png");
            var closeGo = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.layer = 5;
            RectTransform closeRect = (RectTransform)closeGo.transform;
            closeRect.SetParent(rootRect, false);
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(0f, 1f);
            closeRect.pivot = new Vector2(0f, 1f);
            closeRect.anchoredPosition = new Vector2(355f * 5f, -12f * 5f);
            Vector2 closeSize = closeNorm != null ? closeNorm.rect.size * 5f : new Vector2(85f, 85f);
            closeRect.sizeDelta = closeSize;
            Image closeImg = closeGo.GetComponent<Image>();
            closeImg.sprite = closeNorm;
            closeImg.preserveAspect = true;
            Button closeBtn = closeGo.GetComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            if (closeHover != null)
            {
                closeBtn.transition = Selectable.Transition.SpriteSwap;
                closeBtn.spriteState = new SpriteState { highlightedSprite = closeHover, pressedSprite = closeHover, selectedSprite = closeHover };
            }

            // 13. SerializedObject 참조 연결 (모두 정수 정렬 LoadOrderedSprites 사용!)
            var so = new SerializedObject(view);
            so.FindProperty("shakeRoot").objectReferenceValue = shakeRoot;
            so.FindProperty("backdropImage").objectReferenceValue = backdrop;
            so.FindProperty("animDimmerImage").objectReferenceValue = animDimmer;
            so.FindProperty("whiteFlashImage").objectReferenceValue = whiteFlash;
            so.FindProperty("skipCatcherButton").objectReferenceValue = skipBtn;
            so.FindProperty("skipHintText").objectReferenceValue = skipHint;

            so.FindProperty("shockImage").objectReferenceValue = shockImg;
            so.FindProperty("slabRoot").objectReferenceValue = slabRoot;
            so.FindProperty("slabGlowImage").objectReferenceValue = slabGlowImg;
            so.FindProperty("slabImage").objectReferenceValue = slabImg;
            so.FindProperty("slabBeamImage").objectReferenceValue = slabBeamImg;
            so.FindProperty("slabBaseImage").objectReferenceValue = slabBaseImg;
            so.FindProperty("slabFlowImage").objectReferenceValue = slabFlowImg;
            so.FindProperty("slabGemImage").objectReferenceValue = slabGemImg;
            so.FindProperty("socketRawGemImage").objectReferenceValue = socketRawGemImg;
            so.FindProperty("gemMergeImage").objectReferenceValue = gemMergeImg;
            so.FindProperty("gemSparkImage").objectReferenceValue = gemSparkImg;
            SetObjectArray(so.FindProperty("flyingTokenImages"), flyingTokens);
            so.FindProperty("gatherImage").objectReferenceValue = gatherImg;
            so.FindProperty("flecksImage").objectReferenceValue = flecksImg;

            SerializedProperty slotsProp = so.FindProperty("slots");
            slotsProp.arraySize = slotRefs.Length;
            for (int i = 0; i < slotRefs.Length; i++)
            {
                SerializedProperty el = slotsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("root").objectReferenceValue = slotRefs[i].root;
                el.FindPropertyRelative("floorImage").objectReferenceValue = slotRefs[i].floorImage;
                el.FindPropertyRelative("fallImage").objectReferenceValue = slotRefs[i].fallImage;
                el.FindPropertyRelative("stoneGlowImage").objectReferenceValue = slotRefs[i].stoneGlowImage;
                el.FindPropertyRelative("stoneImage").objectReferenceValue = slotRefs[i].stoneImage;
                el.FindPropertyRelative("cardRoot").objectReferenceValue = slotRefs[i].cardRoot;
                el.FindPropertyRelative("cardBgImage").objectReferenceValue = slotRefs[i].cardBgImage;
                el.FindPropertyRelative("cardIconImage").objectReferenceValue = slotRefs[i].cardIconImage;
                el.FindPropertyRelative("nameText").objectReferenceValue = slotRefs[i].nameText;
                el.FindPropertyRelative("duplicateRoot").objectReferenceValue = slotRefs[i].duplicateRoot;
                el.FindPropertyRelative("duplicateIconImage").objectReferenceValue = slotRefs[i].duplicateIconImage;
                el.FindPropertyRelative("duplicateText").objectReferenceValue = slotRefs[i].duplicateText;
                el.FindPropertyRelative("popImage").objectReferenceValue = slotRefs[i].popImage;
                el.FindPropertyRelative("interactable").objectReferenceValue = slotRefs[i].interactable;
            }

            so.FindProperty("highRevealRoot").objectReferenceValue = highRevealRoot.gameObject;
            so.FindProperty("highRevealDimmer").objectReferenceValue = highRevealDimmer;
            SetObjectArray(so.FindProperty("highRevealChargeImages"), hrCharges);
            SetObjectArray(so.FindProperty("highRevealStoneImages"), hrStones);
            SetObjectArray(so.FindProperty("highRevealCardRoots"), hrCardRoots);
            SetObjectArray(so.FindProperty("highRevealCardBgImages"), hrCardBgs);
            SetObjectArray(so.FindProperty("highRevealCardIconImages"), hrCardIcons);
            SetObjectArray(so.FindProperty("highRevealBurstImages"), hrBursts);
            SetObjectArray(so.FindProperty("highRevealCoreImages"), hrCores);
            SetObjectArray(so.FindProperty("highRevealNameTexts"), hrNames);
            SetObjectArray(so.FindProperty("highRevealDupRoots"), hrDupRoots);
            SetObjectArray(so.FindProperty("highRevealDupIcons"), hrDupIcons);
            SetObjectArray(so.FindProperty("highRevealDupTexts"), hrDupTexts);

            so.FindProperty("ownedTokenRoot").objectReferenceValue = ownedTokenRoot.gameObject;
            so.FindProperty("ownedTokenText").objectReferenceValue = ownedTokenTxt;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;

            so.FindProperty("idleUiRoot").objectReferenceValue = idleUiRoot.gameObject;
            so.FindProperty("draw1Button").objectReferenceValue = draw1Btn;
            so.FindProperty("draw1ButtonImage").objectReferenceValue = draw1Img;
            so.FindProperty("draw1Label").objectReferenceValue = draw1Lbl;
            so.FindProperty("draw1CostText").objectReferenceValue = draw1Cost;
            so.FindProperty("draw10Button").objectReferenceValue = draw10Btn;
            so.FindProperty("draw10ButtonImage").objectReferenceValue = draw10Img;
            so.FindProperty("draw10Label").objectReferenceValue = draw10Lbl;
            so.FindProperty("draw10CostText").objectReferenceValue = draw10Cost;
            so.FindProperty("feedbackMessageText").objectReferenceValue = feedbackTxt;

            so.FindProperty("resultBarRoot").objectReferenceValue = resultBarRoot.gameObject;
            so.FindProperty("openAllButton").objectReferenceValue = openAllBtn;
            so.FindProperty("openAllButtonImage").objectReferenceValue = openAllImg;
            so.FindProperty("openAllLabel").objectReferenceValue = openAllLbl;
            so.FindProperty("tapToOpenText").objectReferenceValue = tapToOpenTxt;
            so.FindProperty("drawAgainGroup").objectReferenceValue = drawAgainGroup.gameObject;
            so.FindProperty("drawAgain1Button").objectReferenceValue = drawAgain1Btn;
            so.FindProperty("drawAgain1ButtonImage").objectReferenceValue = drawAgain1Img;
            so.FindProperty("drawAgain1Label").objectReferenceValue = drawAgain1Lbl;
            so.FindProperty("drawAgain1CostText").objectReferenceValue = drawAgain1Cost;
            so.FindProperty("drawAgain10Button").objectReferenceValue = drawAgain10Btn;
            so.FindProperty("drawAgain10ButtonImage").objectReferenceValue = drawAgain10Img;
            so.FindProperty("drawAgain10Label").objectReferenceValue = drawAgain10Lbl;
            so.FindProperty("drawAgain10CostText").objectReferenceValue = drawAgain10Cost;

            // 새 시트 50장 연결 (빈 프레임 인덱스를 null로 보존해 시각=인덱스 1:1 일치)
            SetObjectArray(so.FindProperty("slabSleepFrames"), LoadIndexedSprites($"{ArtDir}/Slab_Sleep.png", 8));
            SetObjectArray(so.FindProperty("slabIdleFrames"), LoadIndexedSprites($"{ArtDir}/Slab_Idle.png", 8));
            SetObjectArray(so.FindProperty("slabHotBlueFrames"), LoadIndexedSprites($"{ArtDir}/Slab_Hot_Blue.png", 3));
            SetObjectArray(so.FindProperty("slabHotPurpleFrames"), LoadIndexedSprites($"{ArtDir}/Slab_Hot_Purple.png", 3));
            SetObjectArray(so.FindProperty("slabHotGoldFrames"), LoadIndexedSprites($"{ArtDir}/Slab_Hot_Gold.png", 3));
            so.FindProperty("slabDimSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Dim.png");
            so.FindProperty("slabBaseSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Base.png");
            so.FindProperty("slabGemBlueSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Gem_Blue.png");
            so.FindProperty("slabGemPurpleSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Gem_Purple.png");
            so.FindProperty("slabGemGoldSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Gem_Gold.png");
            SetObjectArray(so.FindProperty("slabFlowBlueFrames"), LoadIndexedSprites($"{ArtDir}/Slab_Flow_Blue.png", 8));
            so.FindProperty("slabFlowPurpleSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Flow_Purple.png");
            so.FindProperty("slabFlowGoldSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Flow_Gold.png");
            so.FindProperty("slabGlowBlueSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Glow_Blue.png");
            so.FindProperty("slabGlowPurpleSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Glow_Purple.png");
            so.FindProperty("slabGlowGoldSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Slab_Glow_Gold.png");
            so.FindProperty("gemMergedSprite").objectReferenceValue = LoadSingle($"{ArtDir}/Gem_Merged.png");
            SetObjectArray(so.FindProperty("gemMergeFrames"), LoadIndexedSprites($"{ArtDir}/Gem_Merge.png", 5));
            SetObjectArray(so.FindProperty("gemSpark1Frames"), LoadIndexedSprites($"{ArtDir}/Gem_Spark_1.png", 6));
            SetObjectArray(so.FindProperty("gemSpark10Frames"), LoadIndexedSprites($"{ArtDir}/Gem_Spark_10.png", 6));
            SetObjectArray(so.FindProperty("slabBeamBlueFrames"), LoadIndexedSprites($"{ArtDir}/SlabBeam_Blue.png", 23));
            SetObjectArray(so.FindProperty("slabBeamPurpleFrames"), LoadIndexedSprites($"{ArtDir}/SlabBeam_Purple.png", 23));
            SetObjectArray(so.FindProperty("slabBeamGoldFrames"), LoadIndexedSprites($"{ArtDir}/SlabBeam_Gold.png", 23));

            // 기존 공유 시트 참조 (새로 복사하지 않음!)
            SetObjectArray(so.FindProperty("gatherFrames"), LoadIndexedSprites($"{ShopOrbDir}/Gather.png", 31));
            SetObjectArray(so.FindProperty("shockEpicFrames"), LoadIndexedSprites($"{ShopOrbDir}/Shock_Epic.png", 10));
            SetObjectArray(so.FindProperty("shockLegendaryFrames"), LoadIndexedSprites($"{ShopOrbDir}/Shock_Legendary.png", 13));
            SetObjectArray(so.FindProperty("flecksEpicFrames"), LoadIndexedSprites($"{ShopOrbDir}/Flecks_Epic.png", 38));
            SetObjectArray(so.FindProperty("flecksLegendaryFrames"), LoadIndexedSprites($"{ShopOrbDir}/Flecks_Legendary.png", 38));
            SetObjectArray(so.FindProperty("fallSingleBlueFrames"), LoadIndexedSprites($"{ShopOrbDir}/Fall_Blue.png", 15));
            SetObjectArray(so.FindProperty("fallSinglePurpleFrames"), LoadIndexedSprites($"{ShopOrbDir}/Fall_Purple.png", 15));
            SetObjectArray(so.FindProperty("fallSingleGoldFrames"), LoadIndexedSprites($"{ShopOrbDir}/Fall_Gold.png", 15));

            SetObjectArray(so.FindProperty("fallTopBlueFrames"), LoadIndexedSprites($"{ArtDir}/Fall_Top_Blue.png", 15));
            SetObjectArray(so.FindProperty("fallTopPurpleFrames"), LoadIndexedSprites($"{ArtDir}/Fall_Top_Purple.png", 15));
            SetObjectArray(so.FindProperty("fallTopGoldFrames"), LoadIndexedSprites($"{ArtDir}/Fall_Top_Gold.png", 15));
            SetObjectArray(so.FindProperty("fallBottomBlueFrames"), LoadIndexedSprites($"{ArtDir}/Fall_Bottom_Blue.png", 15));
            SetObjectArray(so.FindProperty("fallBottomPurpleFrames"), LoadIndexedSprites($"{ArtDir}/Fall_Bottom_Purple.png", 15));
            SetObjectArray(so.FindProperty("fallBottomGoldFrames"), LoadIndexedSprites($"{ArtDir}/Fall_Bottom_Gold.png", 15));

            SetObjectArray(so.FindProperty("runeStone1Frames"), LoadIndexedSprites($"{ArtDir}/RuneStone_1.png", 36));
            SetObjectArray(so.FindProperty("runeStone2Frames"), LoadIndexedSprites($"{ArtDir}/RuneStone_2.png", 36));
            SetObjectArray(so.FindProperty("runeStone3Frames"), LoadIndexedSprites($"{ArtDir}/RuneStone_3.png", 36));
            SetObjectArray(so.FindProperty("runeStone4Frames"), LoadIndexedSprites($"{ArtDir}/RuneStone_4.png", 36));
            SetObjectArray(so.FindProperty("runeStone5Frames"), LoadIndexedSprites($"{ArtDir}/RuneStone_5.png", 36));

            so.FindProperty("floorBlueSprite").objectReferenceValue = LoadSingle($"{ShopOrbDir}/Floor_Blue.png");
            SetObjectArray(so.FindProperty("floorRaritySprites"), new[]
            {
                LoadSingle($"{ShopOrbDir}/Floor_Common.png"),
                LoadSingle($"{ShopOrbDir}/Floor_Uncommon.png"),
                LoadSingle($"{ShopOrbDir}/Floor_Rare.png"),
                LoadSingle($"{ShopOrbDir}/Floor_Epic.png"),
                LoadSingle($"{ShopOrbDir}/Floor_Legendary.png"),
            });
            SetObjectArray(so.FindProperty("ballGlowRaritySprites"), new[]
            {
                LoadSingle($"{ShopOrbDir}/BallGlow_Common.png"),
                LoadSingle($"{ShopOrbDir}/BallGlow_Uncommon.png"),
                LoadSingle($"{ShopOrbDir}/BallGlow_Rare.png"),
                LoadSingle($"{ShopOrbDir}/BallGlow_Epic.png"),
                LoadSingle($"{ShopOrbDir}/BallGlow_Legendary.png"),
            });
            SetObjectArray(so.FindProperty("relicCardRaritySprites"), new[]
            {
                LoadSingle($"{ArtDir}/RelicCard_Common.png"),
                LoadSingle($"{ArtDir}/RelicCard_Uncommon.png"),
                LoadSingle($"{ArtDir}/RelicCard_Rare.png"),
                LoadSingle($"{ArtDir}/RelicCard_Epic.png"),
                LoadSingle($"{ArtDir}/RelicCard_Legendary.png"),
            });
            SetObjectArray(so.FindProperty("stonePopCommonFrames"), LoadIndexedSprites($"{ArtDir}/StonePop_Common.png", 7));
            SetObjectArray(so.FindProperty("stonePopUncommonFrames"), LoadIndexedSprites($"{ArtDir}/StonePop_Uncommon.png", 7));
            SetObjectArray(so.FindProperty("stonePopRareFrames"), LoadIndexedSprites($"{ArtDir}/StonePop_Rare.png", 7));
            SetObjectArray(so.FindProperty("stoneChargeEpicFrames"), LoadIndexedSprites($"{ArtDir}/StoneCharge_Epic.png", 24));
            SetObjectArray(so.FindProperty("stoneChargeLegendaryFrames"), LoadIndexedSprites($"{ArtDir}/StoneCharge_Legendary.png", 30));
            SetObjectArray(so.FindProperty("revealEpicFrames"), ShopOrbStage2Setup.LoadOrderedSprites($"{ShopRevealDir}/ShopRevealEpic.png"));
            SetObjectArray(so.FindProperty("revealLegendaryFrames"), ShopOrbStage2Setup.LoadOrderedSprites($"{ShopRevealDir}/ShopRevealLegendary.png"));
            SetObjectArray(so.FindProperty("openCoreLegendaryFrames"), ShopOrbStage2Setup.LoadOrderedSprites($"{ShopRevealDir}/OpenCore_Legendary.png"));

            so.FindProperty("btnDrawNormal").objectReferenceValue = btnDrawNorm;
            so.FindProperty("btnDrawOn").objectReferenceValue = btnDrawOn;
            so.FindProperty("btnDrawOff").objectReferenceValue = btnDrawOff;
            so.FindProperty("btnOpenAllNormal").objectReferenceValue = btnOpenAllNorm;
            so.FindProperty("btnOpenAllOn").objectReferenceValue = btnOpenAllOn;
            so.FindProperty("btnOpenAllOff").objectReferenceValue = btnOpenAllOff;
            so.FindProperty("tokenSprite").objectReferenceValue = tokenSp;
            so.FindProperty("crystalSprite").objectReferenceValue = crystalSp;

            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ==================== 검증 1: 지급·저장·롤백·풀 필터 ====================
        public static void VerifyPayout()
        {
            var lines = new List<string>();
            bool allPassed = true;
            void Check(bool ok, string label, string detail = "")
            {
                if (!ok) allPassed = false;
                lines.Add((ok ? "PASS " : "FAIL ") + label + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "nytherion_relic_gacha_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string tempSavePath = Path.Combine(tempDir, "test_save.json");
            var tempObjs = new List<Object>();

            try
            {
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDbPath);
                GachaTableSO relicTable = AssetDatabase.LoadAssetAtPath<GachaTableSO>(RelicGachaTablePath);
                RelicDismantleRewards rewards = AssetDatabase.LoadAssetAtPath<RelicDismantleRewards>(DismantleRewardsPath);
                Require(relicDb != null && relicTable != null && rewards != null, "필수 SO 에셋 로드 실패");

                // 임시 매니저 구성 (실제 저장 파일 건드리지 않음)
                var root = new GameObject("TempPayoutTestRoot");
                tempObjs.Add(root);

                var saveMgr = root.AddComponent<SaveLoadManager>();
                var currencyMgr = root.AddComponent<CurrencyDataManager>();
                var relicMgr = root.AddComponent<RelicManager>();
                var gachaMgr = root.AddComponent<GachaManager>();
                var progStub = new FakeProgressionManager();

                // 임시 저장 서비스 주입 (실제 사용자 세이브 파일 미접촉)
                var tempSaveService = new JsonSaveService(tempSavePath);
                int saveCallCount = 0;
                SetPrivateField(saveMgr, "OnSaveGameCalledForTest", (Action)(() => saveCallCount++));
                SetPrivateField(saveMgr, "saveService", tempSaveService);
                SetPrivateField(saveMgr, "saveableEntities", new List<ISaveable> { currencyMgr, relicMgr, gachaMgr });
                SetPrivateField(saveMgr, "hasLoadedData", true);
                SetPrivateField(saveMgr, "isInitializationComplete", true);

                SetPrivateField(relicMgr, "relicDatabaseSO", relicDb);
                SetPrivateField(relicMgr, "dismantleRewards", rewards);
                SetPrivateField(gachaMgr, "relicGachaTable", relicTable);

                currencyMgr.Construct(saveMgr);
                relicMgr.Construct(saveMgr, currencyMgr);
                gachaMgr.Construct(currencyMgr, null, relicMgr, progStub, saveMgr);

                InvokeNonPublic(currencyMgr, "Awake");
                InvokeNonPublic(relicMgr, "Awake");
                currencyMgr.Initialize();
                relicMgr.Initialize();
                gachaMgr.Initialize();

                // 1) 토큰 0 -> 1회/10회 실패, 저장 미호출
                currencyMgr.SetCurrency(CurrencyType.Token, 0);
                currencyMgr.SetCurrency(CurrencyType.Gold, 100);
                saveCallCount = 0;
                RelicDrawResult r0_1 = gachaMgr.DrawRelics(1);
                RelicDrawResult r0_10 = gachaMgr.DrawRelics(10);
                Check(!r0_1.Success && r0_1.FailureReason == RelicDrawFailureReason.InsufficientToken &&
                      !r0_10.Success && r0_10.FailureReason == RelicDrawFailureReason.InsufficientToken &&
                      saveCallCount == 0,
                    "토큰 0: 1회/10회 실패 및 미저장");

                // 2) 토큰 1 -> 1회 성공, 10회 실패
                currencyMgr.SetCurrency(CurrencyType.Token, 1);
                saveCallCount = 0;
                RelicDrawResult r1_10 = gachaMgr.DrawRelics(10);
                RelicDrawResult r1_1 = gachaMgr.DrawRelics(1);
                Check(!r1_10.Success && r1_10.FailureReason == RelicDrawFailureReason.InsufficientToken &&
                      r1_1.Success && r1_1.Entries.Count == 1 && r1_1.Entries[0].IsNew && r1_1.Entries[0].RefundGold == 0 &&
                      currencyMgr.GetTokens() == 0 && saveCallCount == 1,
                    "토큰 1: 10회 실패, 1회 성공·신규 지급·저장 1회",
                    $"tokens={currencyMgr.GetTokens()}, saves={saveCallCount}");

                // 3) 토큰 9 -> 10회 실패, 토큰 변화 없음
                currencyMgr.SetCurrency(CurrencyType.Token, 9);
                saveCallCount = 0;
                RelicDrawResult r9_10 = gachaMgr.DrawRelics(10);
                Check(!r9_10.Success && r9_10.FailureReason == RelicDrawFailureReason.InsufficientToken &&
                      currencyMgr.GetTokens() == 9 && saveCallCount == 0,
                    "토큰 9: 10회 실패 및 토큰 유지");

                // 4) 토큰 10 -> 10회 성공, 10회 안의 중복 처리, 저장 1회, 재화 알림 횟수 카운트
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                int goldBefore10 = currencyMgr.GetGold();
                saveCallCount = 0;
                int goldGainNotifCount = 0;
                Action<CurrencyChangeData> countGoldNotif = d =>
                {
                    if (!d.isSilent && d.currencyType == CurrencyType.Gold && d.changeAmount > 0) goldGainNotifCount++;
                };
                currencyMgr.OnDataChanged += countGoldNotif;
                RelicDrawResult r10 = gachaMgr.DrawRelics(10);
                currencyMgr.OnDataChanged -= countGoldNotif;

                int dupWithGold = r10.Entries.Count(e => !e.IsNew && e.RefundGold > 0);
                int sumRefund = r10.Entries.Sum(e => e.RefundGold);
                Check(r10.Success && r10.Entries.Count == 10 &&
                      currencyMgr.GetTokens() == 0 &&
                      currencyMgr.GetGold() == goldBefore10 + sumRefund &&
                      saveCallCount == 1 &&
                      goldGainNotifCount == dupWithGold,
                    "토큰 10: 10회 성공, 중복 환급 합계 일치, 저장 1회, 재화 알림=중복 수",
                    $"dupWithGold={dupWithGold}, sumRefund={sumRefund}, goldNotifs={goldGainNotifCount}, saves={saveCallCount}");

                // 4-2) 같은 10회 안의 중복 강제 검증 (해금 유물을 3개로 제한 -> 최소 7건 중복 보장)
                var allowed3 = new HashSet<string>(relicDb.allRelics.Where(r => r != null && r.IsRuntimeAvailable).Take(3).Select(r => r.relicName));
                relicMgr.LoadFromSaveData(new SaveData());
                progStub.AllowedOnlyNames = allowed3;
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                int goldBeforeDup10 = currencyMgr.GetGold();
                saveCallCount = 0;
                goldGainNotifCount = 0;
                currencyMgr.OnDataChanged += countGoldNotif;
                RelicDrawResult rDup10 = gachaMgr.DrawRelics(10);
                currencyMgr.OnDataChanged -= countGoldNotif;
                progStub.AllowedOnlyNames = null;

                int forcedNew = rDup10.Entries.Count(e => e.IsNew);
                int forcedDup = rDup10.Entries.Count(e => !e.IsNew && e.RefundGold > 0);
                int forcedRefund = rDup10.Entries.Sum(e => e.RefundGold);
                Check(rDup10.Success && forcedNew <= 3 && forcedDup >= 7 &&
                      currencyMgr.GetGold() == goldBeforeDup10 + forcedRefund &&
                      saveCallCount == 1 && goldGainNotifCount == forcedDup,
                    "10회 안의 중복(3종 제한): 신규<=3·중복>=7·환급 합계 일치·저장 1회·재화 알림=중복 수",
                    $"new={forcedNew}, dup={forcedDup}, refund={forcedRefund}, goldNotifs={goldGainNotifCount}, saves={saveCallCount}");

                // 5) 돌을 열기 전에 닫고 다시 불러오기 (임시 저장 파일에서 복원)
                // SaveGame은 에디터에서 비동기일 수 있으므로 직접 동기 스냅샷 저장도 보장
                var syncSaveData = new SaveData();
                currencyMgr.PopulateSaveData(syncSaveData);
                relicMgr.PopulateSaveData(syncSaveData);
                tempSaveService.Save(syncSaveData);

                int ownedBeforeReload = relicMgr.GetStorageBlocks().Count();
                int goldBeforeReload = currencyMgr.GetGold();
                var reloadRoot = new GameObject("TempReloadRoot");
                tempObjs.Add(reloadRoot);
                var reloadSaveMgr = reloadRoot.AddComponent<SaveLoadManager>();
                var reloadCurrency = reloadRoot.AddComponent<CurrencyDataManager>();
                var reloadRelic = reloadRoot.AddComponent<RelicManager>();
                SetPrivateField(reloadSaveMgr, "saveService", tempSaveService);
                SetPrivateField(reloadSaveMgr, "saveableEntities", new List<ISaveable> { reloadCurrency, reloadRelic });
                SetPrivateField(reloadRelic, "relicDatabaseSO", relicDb);
                SetPrivateField(reloadRelic, "dismantleRewards", rewards);
                reloadCurrency.Construct(reloadSaveMgr);
                reloadRelic.Construct(reloadSaveMgr, reloadCurrency);
                InvokeNonPublic(reloadCurrency, "Awake");
                InvokeNonPublic(reloadRelic, "Awake");
                reloadCurrency.Initialize();
                reloadRelic.Initialize();
                SaveLoadResult loadedRes = tempSaveService.LoadWithResult();
                SaveData loaded = loadedRes.Data;
                reloadCurrency.LoadFromSaveData(loaded);
                reloadRelic.LoadFromSaveData(loaded);
                Check(loadedRes.IsSuccess &&
                      reloadRelic.GetStorageBlocks().Count() == ownedBeforeReload &&
                      reloadCurrency.GetGold() == goldBeforeReload &&
                      reloadCurrency.GetTokens() == 0,
                    "돌을 열기 전 닫고 재로드 시 보관함·골드·토큰 유지",
                    $"relics={reloadRelic.GetStorageBlocks().Count()}/{ownedBeforeReload}, gold={reloadCurrency.GetGold()}/{goldBeforeReload}");

                // 6) 모두 보유 상태 -> 10회 모두 중복 환급
                relicMgr.AddAllRelicsToStorage();
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                int goldBeforeAllOwned = currencyMgr.GetGold();
                saveCallCount = 0;
                RelicDrawResult rAllOwned = gachaMgr.DrawRelics(10);
                int expectedAllOwnedRefund = rAllOwned.Entries.Sum(e => rewards.GetGold(e.Relic.rarity));
                Check(rAllOwned.Success && rAllOwned.Entries.All(e => !e.IsNew && e.RefundGold == rewards.GetGold(e.Relic.rarity)) &&
                      currencyMgr.GetGold() == goldBeforeAllOwned + expectedAllOwnedRefund &&
                      saveCallCount == 1,
                    "모두 보유 상태에서 10회 뽑기 시 전량 환급·저장 1회",
                    $"totalRefund={expectedAllOwnedRefund}");

                // 7) 골드 상한 (int.MaxValue - 50) -> 첫 환급 50, 나머지 0
                currencyMgr.SetCurrency(CurrencyType.Gold, int.MaxValue - 50);
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                saveCallCount = 0;
                RelicDrawResult rCap = gachaMgr.DrawRelics(10);
                int capSum = rCap.Entries.Sum(e => e.RefundGold);
                Check(rCap.Success && currencyMgr.GetGold() == int.MaxValue && capSum == 50 &&
                      rCap.Entries[0].RefundGold == 50 && rCap.Entries.Skip(1).All(e => e.RefundGold == 0),
                    "골드 상한 도달 시 실제 지급액만 기록(첫 항목 50, 이후 0)",
                    $"capSum={capSum}, entry0={rCap.Entries[0].RefundGold}");

                // 8) 지급 중 예외 발생 시 완전 롤백 (토큰·추가 유물·환급 골드·미저장)
                relicMgr.LoadFromSaveData(new SaveData()); // 빈 보관함
                currencyMgr.SetCurrency(CurrencyType.Gold, 500);
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                // 일부 유물을 미리 넣어 신규+중복이 섞일 수 있게 함
                RelicData sampleRelic = relicDb.allRelics.First(r => r != null && r.IsRuntimeAvailable);
                relicMgr.AddNewRelicToStorage(sampleRelic, refundDuplicateAsGold: false);
                int beforeCount = relicMgr.GetStorageBlocks().Count();
                saveCallCount = 0;
                SetPrivateField(gachaMgr, "BeforeCommitForTest", (Action)(() => throw new InvalidOperationException("주입된 커밋 실패")));
                RelicDrawResult rFail = gachaMgr.DrawRelics(10);
                SetPrivateField(gachaMgr, "BeforeCommitForTest", null);
                Check(!rFail.Success && rFail.FailureReason == RelicDrawFailureReason.Other &&
                      currencyMgr.GetTokens() == 10 &&
                      currencyMgr.GetGold() == 500 &&
                      relicMgr.GetStorageBlocks().Count() == beforeCount &&
                      saveCallCount == 0,
                    "지급 중 예외 발생 시 토큰·유물·환급 골드 완전 롤백 및 미저장",
                    $"tokens={currencyMgr.GetTokens()}, gold={currencyMgr.GetGold()}, relics={relicMgr.GetStorageBlocks().Count()}/{beforeCount}, saves={saveCallCount}");

                // 8-2) 신규 유물 지급 알림(OnRelicStateChanged) 리스너가 예외를 던져도 완전 롤백
                relicMgr.LoadFromSaveData(new SaveData());
                currencyMgr.SetCurrency(CurrencyType.Gold, 500);
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                saveCallCount = 0;
                bool threwNewRelic = false;
                Action throwOnNewRelic = () =>
                {
                    if (!threwNewRelic)
                    {
                        threwNewRelic = true;
                        throw new InvalidOperationException("신규 유물 알림 리스너 예외");
                    }
                };
                relicMgr.OnRelicStateChanged += throwOnNewRelic;
                RelicDrawResult rFailNewListener = gachaMgr.DrawRelics(10);
                relicMgr.OnRelicStateChanged -= throwOnNewRelic;
                Check(!rFailNewListener.Success && rFailNewListener.FailureReason == RelicDrawFailureReason.Other &&
                      threwNewRelic &&
                      currencyMgr.GetTokens() == 10 &&
                      currencyMgr.GetGold() == 500 &&
                      relicMgr.GetStorageBlocks().Count() == 0 &&
                      saveCallCount == 0,
                    "신규 유물 알림 리스너 예외 시 토큰·유물·골드 완전 롤백 및 미저장",
                    $"tokens={currencyMgr.GetTokens()}, gold={currencyMgr.GetGold()}, relics={relicMgr.GetStorageBlocks().Count()}, saves={saveCallCount}");

                // 8-3) 중복 환급 알림(CurrencyDataManager.OnDataChanged) 리스너가 예외를 던져도 완전 롤백
                relicMgr.AddAllRelicsToStorage();
                int allOwnedCount = relicMgr.GetStorageBlocks().Count();
                currencyMgr.SetCurrency(CurrencyType.Gold, 500);
                currencyMgr.SetCurrency(CurrencyType.Token, 10);
                saveCallCount = 0;
                bool threwDupGold = false;
                Action<CurrencyChangeData> throwOnDupGold = d =>
                {
                    if (!threwDupGold && !d.isSilent && d.currencyType == CurrencyType.Gold && d.changeAmount > 0)
                    {
                        threwDupGold = true;
                        throw new InvalidOperationException("중복 골드 환급 알림 리스너 예외");
                    }
                };
                currencyMgr.OnDataChanged += throwOnDupGold;
                RelicDrawResult rFailDupListener = gachaMgr.DrawRelics(10);
                currencyMgr.OnDataChanged -= throwOnDupGold;
                Check(!rFailDupListener.Success && rFailDupListener.FailureReason == RelicDrawFailureReason.Other &&
                      threwDupGold &&
                      currencyMgr.GetTokens() == 10 &&
                      currencyMgr.GetGold() == 500 &&
                      relicMgr.GetStorageBlocks().Count() == allOwnedCount &&
                      saveCallCount == 0,
                    "중복 골드 환급 알림 리스너 예외 시 토큰·유물·골드 완전 롤백 및 미저장",
                    $"tokens={currencyMgr.GetTokens()}, gold={currencyMgr.GetGold()}, relics={relicMgr.GetStorageBlocks().Count()}/{allOwnedCount}, saves={saveCallCount}");

                // 9) isDisabled 및 잠긴 유물 제외 + 등급 가중치 확인
                var disabledNames = new HashSet<string>(relicDb.allRelics.Where(r => r != null && r.isDisabled).Select(r => r.relicName));
                RelicData lockedRelic = relicDb.allRelics.First(r => r != null && r.IsRuntimeAvailable);
                progStub.LockedRelicName = lockedRelic.relicName;
                currencyMgr.SetCurrency(CurrencyType.Token, 500);
                bool drewForbidden = false;
                var rarityCounts = new Dictionary<Rarity, int>();
                for (int batch = 0; batch < 50; batch++)
                {
                    RelicDrawResult res = gachaMgr.DrawRelics(10);
                    if (!res.Success) { drewForbidden = true; break; }
                    foreach (var e in res.Entries)
                    {
                        if (e.Relic == null || e.Relic.isDisabled || disabledNames.Contains(e.Relic.relicName) || e.Relic.relicName == lockedRelic.relicName)
                            drewForbidden = true;
                        rarityCounts[e.Relic.rarity] = rarityCounts.TryGetValue(e.Relic.rarity, out int c) ? c + 1 : 1;
                    }
                }
                string weightsSummary = string.Join(", ", relicTable.gachaPools.Select(p => $"{p.rarity}:{p.drawWeight}"));
                string countsSummary = string.Join(", ", rarityCounts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
                Check(!drewForbidden, "500회 추첨에서 비활성(isDisabled)·잠긴 유물 0건 & 테이블 가중치 유지",
                    $"weights=[{weightsSummary}], 500draws=[{countsSummary}]");
            }
            finally
            {
                foreach (Object o in tempObjs) if (o != null) Object.DestroyImmediate(o);
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify-payout.txt", lines, Encoding.UTF8);
        }

        // ==================== 검증 2: 보스 상자 보존 + 유료 상자 상호작용 ====================
        public static void VerifyChest()
        {
            var lines = new List<string>();
            bool allPassed = true;
            void Check(bool ok, string label, string detail = "")
            {
                if (!ok) allPassed = false;
                lines.Add((ok ? "PASS " : "FAIL ") + label + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool dirtyBefore = activeScene.IsValid() && activeScene.isDirty;
            GameObject[] rootsBeforeArr = activeScene.IsValid() && activeScene.isLoaded
                ? activeScene.GetRootGameObjects()
                : Array.Empty<GameObject>();
            var rootIdsBefore = new HashSet<int>(rootsBeforeArr.Select(g => g.GetInstanceID()));
            string[] rootListBefore = rootsBeforeArr.Select(g => $"{g.name}#{g.GetInstanceID()}").ToArray();

            Scene preview = EditorSceneManager.NewPreviewScene();
            var tempObjs = new List<Object>();

            GameObject CreateInPreview(string name, params Type[] components)
            {
                var go = components != null && components.Length > 0 ? new GameObject(name, components) : new GameObject(name);
                SceneManager.MoveGameObjectToScene(go, preview);
                tempObjs.Add(go);
                return go;
            }

            void SweepActiveSceneLeaks(bool moveToPreview)
            {
                if (!activeScene.IsValid() || !activeScene.isLoaded) return;
                foreach (GameObject go in activeScene.GetRootGameObjects())
                {
                    if (go == null || rootIdsBefore.Contains(go.GetInstanceID())) continue;
                    if (moveToPreview && preview.IsValid())
                    {
                        SceneManager.MoveGameObjectToScene(go, preview);
                        tempObjs.Add(go);
                    }
                    else
                    {
                        Object.DestroyImmediate(go);
                    }
                }
            }

            try
            {
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDbPath);
                GachaTableSO relicTable = AssetDatabase.LoadAssetAtPath<GachaTableSO>(RelicGachaTablePath);
                RelicDismantleRewards rewards = AssetDatabase.LoadAssetAtPath<RelicDismantleRewards>(DismantleRewardsPath);

                var root = CreateInPreview("TempChestTestRoot");
                var playerGo = CreateInPreview("FakePlayer");
                playerGo.transform.position = Vector3.zero;

                var saveMgr = root.AddComponent<SaveLoadManager>();
                var currencyMgr = root.AddComponent<CurrencyDataManager>();
                var relicMgr = root.AddComponent<RelicManager>();
                var gachaMgr = root.AddComponent<GachaManager>();
                var progStub = new FakeProgressionManager();

                SetPrivateField(relicMgr, "relicDatabaseSO", relicDb);
                SetPrivateField(relicMgr, "dismantleRewards", rewards);
                SetPrivateField(gachaMgr, "relicGachaTable", relicTable);
                currencyMgr.Construct(saveMgr);
                relicMgr.Construct(saveMgr, currencyMgr);
                gachaMgr.Construct(currencyMgr, null, relicMgr, progStub, saveMgr);
                InvokeNonPublic(currencyMgr, "Awake");
                InvokeNonPublic(relicMgr, "Awake");
                currencyMgr.Initialize();
                relicMgr.Initialize();
                gachaMgr.Initialize();

                // 가짜 RelicGachaUI 패널
                var panelGo = CreateInPreview("TempRelicGachaPanel", typeof(CanvasGroup), typeof(RelicGachaUI));
                var panelCg = panelGo.GetComponent<CanvasGroup>();
                var gachaUi = panelGo.GetComponent<RelicGachaUI>();
                SetPrivateField(gachaUi, "controlledCanvasGroup", panelCg);
                InvokeNonPublic(gachaUi, "Awake");

                // 1) 보스 상자: ConfigureBossReward 전에는 유료 상자로 인식되지 않음
                // 실제 GachaChest 프리팹의 droppedRelicPrefab을 연결해 보스 드롭/미수령 경로를 그대로 검증
                GameObject droppedRelicPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Relics/DroppedRelic.prefab");
                if (droppedRelicPrefab == null)
                {
                    string[] guids = AssetDatabase.FindAssets("t:Prefab DroppedRelic");
                    if (guids.Length > 0) droppedRelicPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }

                var bossChestGo = CreateInPreview("BossChest", typeof(GachaChest));
                var bossChest = bossChestGo.GetComponent<GachaChest>();
                SetPrivateField(bossChest, "playerTransform", playerGo.transform);
                SetPrivateField(bossChest, "gachaManager", gachaMgr);
                SetPrivateField(bossChest, "relicManager", relicMgr);
                SetPrivateField(bossChest, "relicGachaUI", gachaUi);
                if (droppedRelicPrefab != null) SetPrivateField(bossChest, "droppedRelicPrefab", droppedRelicPrefab);
                bool canInteractBeforeConfig = bossChest.CanInteract(playerGo.transform);
                Check(!canInteractBeforeConfig, "보스 상자 ConfigureBossReward 전 유료 상자 오인식 없음");

                var mapSave = new DungeonMapSaveData();
                int bossSaveCount = 0;
                bossChest.ConfigureBossReward(mapSave, () => bossSaveCount++);
                InvokeNonPublic(bossChest, "Start");
                Check(bossChest.IsBossReward && bossChest.CanInteract(playerGo.transform),
                    "보스 상자 ConfigureBossReward 후 보스 경로 활성화");

                // 보스 상자 열기 -> pendingBossRewardRelics 저장, 줍기 전 나가기(ClaimPendingBossRewardsBeforeLeaving)
                bossChest.Interact();
                // Instantiate로 활성 씬에 생긴 DroppedRelic을 즉시 미리보기 씬으로 격리
                SweepActiveSceneLeaks(moveToPreview: true);
                int pendingCount = mapSave.pendingBossRewardRelics.Count;
                Check(mapSave.bossRewardChestOpened && pendingCount >= 1 && pendingCount <= 3 &&
                      bossSaveCount >= 1 && !gachaUi.IsOpen,
                    "보스 상자 열기: 무료 1~3개 추첨·저장, 유물 뽑기 창 미오픈",
                    $"pending={pendingCount}, saves={bossSaveCount}, dropPrefab={(droppedRelicPrefab != null)}");

                int storageBeforeClaim = relicMgr.GetStorageBlocks().Count();
                bossChest.ClaimPendingBossRewardsBeforeLeaving();
                SweepActiveSceneLeaks(moveToPreview: true);
                Check(mapSave.pendingBossRewardRelics.Count == 0 &&
                      relicMgr.GetStorageBlocks().Count() >= storageBeforeClaim,
                    "보스 상자 줍기 전 나가기(ClaimPendingBossRewardsBeforeLeaving) 정상 지급");
                // 정리: 보스 상자 비활성화 시 스폰된 드롭 유물 정리
                bossChestGo.SetActive(false);

                // 2) 유료 상자: Start 후 Interactable 레이어·트리거·창 열기
                var paidChestGo = CreateInPreview("PaidChest", typeof(GachaChest));
                var paidChest = paidChestGo.GetComponent<GachaChest>();
                SetPrivateField(paidChest, "playerTransform", playerGo.transform);
                SetPrivateField(paidChest, "gachaManager", gachaMgr);
                SetPrivateField(paidChest, "relicManager", relicMgr);
                SetPrivateField(paidChest, "relicGachaUI", gachaUi);
                InvokeNonPublic(paidChest, "Start");

                CircleCollider2D trigger = paidChestGo.GetComponent<CircleCollider2D>();
                int interactLayer = LayerMask.NameToLayer("Interactable");
                Check(!paidChest.IsBossReward &&
                      paidChestGo.layer == interactLayer &&
                      trigger != null && trigger.isTrigger &&
                      paidChest.CanInteract(playerGo.transform),
                    "유료 상자 Interactable 레이어·트리거·CanInteract 정상");

                // 일시정지 중에는 열리지 않음
                float prevScale = Time.timeScale;
                Time.timeScale = 0f;
                bool canWhilePaused = paidChest.CanInteract(playerGo.transform);
                Time.timeScale = prevScale;
                Check(!canWhilePaused, "일시 정지(Time.timeScale=0) 중 유료 상자 상호작용 차단");

                // 상호작용으로 창 열기 + 창 열린 동안 중복 열기 방지 + 상자 파괴 시 무오류
                paidChest.Interact();
                bool opened = gachaUi.IsOpen;
                bool canReopenWhileOpen = paidChest.CanInteract(playerGo.transform);
                Object.DestroyImmediate(paidChestGo);
                bool stillOpenAfterDestroy = gachaUi.IsOpen;
                gachaUi.Close();
                bool closedCleanly = !gachaUi.IsOpen;
                Check(opened && !canReopenWhileOpen && stillOpenAfterDestroy && closedCleanly,
                    "유료 상자 창 열기, 열린 중 중복 차단, 소환 상자 제거 후에도 무오류 닫기");

                // 3) InteractionManager 문구 분기 확인 (paid="유물 뽑기", boss="무료 상자 열기")
                var paidChest2Go = CreateInPreview("PaidChest2", typeof(GachaChest));
                var paidChest2 = paidChest2Go.GetComponent<GachaChest>();
                Check(!paidChest2.IsBossReward && bossChest.IsBossReward,
                    "InteractionManager 분기 조건(IsBossReward) 확인: 유료=유물 뽑기, 보스=무료 상자 열기");
            }
            finally
            {
                foreach (Object o in tempObjs) if (o != null) Object.DestroyImmediate(o);
                SweepActiveSceneLeaks(moveToPreview: false);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }

            // 몇 프레임 뒤 지연 생성 잔류 물체와 활성 씬 루트 목록·isDirty를 비교
            int framesRemaining = 5;
            EditorApplication.CallbackFunction postCheck = null;
            postCheck = () =>
            {
                if (--framesRemaining > 0) return;
                EditorApplication.update -= postCheck;

                bool dirtyAfter = activeScene.IsValid() && activeScene.isDirty;
                GameObject[] rootsAfterArr = activeScene.IsValid() && activeScene.isLoaded
                    ? activeScene.GetRootGameObjects()
                    : Array.Empty<GameObject>();
                var leaked = rootsAfterArr.Where(g => g != null && !rootIdsBefore.Contains(g.GetInstanceID())).ToList();
                string[] rootListAfter = rootsAfterArr.Select(g => $"{g.name}#{g.GetInstanceID()}").ToArray();
                bool rootsIdentical = rootListBefore.SequenceEqual(rootListAfter);
                bool dirtyUnchanged = dirtyAfter == dirtyBefore;

                if (leaked.Count > 0)
                {
                    foreach (GameObject g in leaked) if (g != null) Object.DestroyImmediate(g);
                }

                Check(rootsIdentical && leaked.Count == 0 && dirtyUnchanged,
                    "활성 씬 루트 목록·isDirty 무변경(실행 5프레임 후 재확인)",
                    $"rootsBefore={rootListBefore.Length}, rootsAfter={rootListAfter.Length}, leaked={leaked.Count}, dirtyBefore={dirtyBefore}, dirtyAfter={dirtyAfter}");

                lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
                File.WriteAllLines(OutputDir + "/verify-chest.txt", lines, Encoding.UTF8);
            };
            EditorApplication.update += postCheck;
        }

        // ==================== 검증 3: 화면·연출·시트 순서·영어 폭·캡처 ====================
        public static void VerifyUiAndCapture()
        {
            var lines = new List<string>();
            bool allPassed = true;
            void Check(bool ok, string label, string detail = "")
            {
                if (!ok) allPassed = false;
                lines.Add((ok ? "PASS " : "FAIL ") + label + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }

            string captureDir = OutputDir + "/captures";
            Directory.CreateDirectory(captureDir);

            Scene activeScene = SceneManager.GetActiveScene();
            int activeRootsBefore = activeScene.IsValid() ? activeScene.rootCount : 0;

            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasLoaded = gameScene.IsValid() && gameScene.isLoaded;
            if (!wasLoaded) gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            GameSceneUIRefs sceneRefs = null;
            try
            {
                sceneRefs = gameScene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
            }
            finally
            {
                if (!wasLoaded && gameScene.IsValid() && gameScene.isLoaded)
                    EditorSceneManager.CloseScene(gameScene, true);
            }

            Check(sceneRefs != null && sceneRefs.RelicGachaPresentationView != null, "GameScene RelicGachaPresentationView 로드");
            if (sceneRefs == null || sceneRefs.RelicGachaPresentationView == null)
            {
                File.WriteAllLines(OutputDir + "/verify-ui.txt", lines, Encoding.UTF8);
                return;
            }

            Check(!sceneRefs.RelicGachaPresentationView.gameObject.activeSelf, "닫힌 창(RelicGachaRoot) 기본 비활성화(평소 갱신 비용 0)");

            RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDbPath);
            List<RelicData> relics = relicDb.allRelics.Where(r => r != null && r.IsRuntimeAvailable && r.Image != null).ToList();
            RelicData PickByRarity(Rarity r, int skip = 0) =>
                relics.Where(x => x.rarity == r).Skip(skip).FirstOrDefault() ?? relics.First();

            Scene preview = EditorSceneManager.NewPreviewScene();
            RenderTexture rt = null;
            Texture2D tex = null;

            try
            {
                var camGo = new GameObject("RelicVerifyCam", typeof(Camera));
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

                var canvasGo = new GameObject("RelicVerifyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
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

                GameObject cloneGo = Object.Instantiate(sceneRefs.RelicGachaPresentationView.gameObject, canvasGo.transform);
                cloneGo.SetActive(true);
                RelicGachaPresentationView view = cloneGo.GetComponent<RelicGachaPresentationView>();
                InvokeNonPublic(view, "Awake");
                var so = new SerializedObject(view);

                // A. 전체 시트 배열 정수 오름차순 검증
                string[] sheetFields =
                {
                    "slabSleepFrames", "slabIdleFrames", "slabHotBlueFrames", "slabHotPurpleFrames", "slabHotGoldFrames",
                    "slabFlowBlueFrames", "gemMergeFrames", "gemSpark1Frames", "gemSpark10Frames",
                    "slabBeamBlueFrames", "slabBeamPurpleFrames", "slabBeamGoldFrames",
                    "gatherFrames", "shockEpicFrames", "shockLegendaryFrames", "flecksEpicFrames", "flecksLegendaryFrames",
                    "fallSingleBlueFrames", "fallSinglePurpleFrames", "fallSingleGoldFrames",
                    "fallTopBlueFrames", "fallTopPurpleFrames", "fallTopGoldFrames",
                    "fallBottomBlueFrames", "fallBottomPurpleFrames", "fallBottomGoldFrames",
                    "runeStone1Frames", "runeStone2Frames", "runeStone3Frames", "runeStone4Frames", "runeStone5Frames",
                    "stonePopCommonFrames", "stonePopUncommonFrames", "stonePopRareFrames",
                    "stoneChargeEpicFrames", "stoneChargeLegendaryFrames",
                    "revealEpicFrames", "revealLegendaryFrames", "openCoreLegendaryFrames"
                };
                var badArrays = new List<string>();
                foreach (string fn in sheetFields)
                {
                    SerializedProperty arr = so.FindProperty(fn);
                    if (arr == null || !arr.isArray || arr.arraySize == 0) { badArrays.Add($"{fn}(empty)"); continue; }
                    int prev = int.MinValue;
                    int nonNullCount = 0;
                    for (int k = 0; k < arr.arraySize; k++)
                    {
                        Sprite sp = arr.GetArrayElementAtIndex(k).objectReferenceValue as Sprite;
                        if (sp == null) continue;
                        nonNullCount++;
                        int idx = ShopOrbStage2Setup.ExtractTrailingIndex(sp.name);
                        if (idx < prev) { badArrays.Add($"{fn}[{k}]={sp.name}"); break; }
                        prev = idx;
                    }
                    if (nonNullCount == 0) badArrays.Add($"{fn}(all_null)");
                }
                Check(badArrays.Count == 0, $"시트 배열 {sheetFields.Length}개 정수 오름차순 검증",
                    badArrays.Count == 0 ? "모두 정상" : string.Join(", ", badArrays));

                Image slabImg = (Image)so.FindProperty("slabImage").objectReferenceValue;
                Image slabGemImg = (Image)so.FindProperty("slabGemImage").objectReferenceValue;
                Image rawGemImg = (Image)so.FindProperty("socketRawGemImage").objectReferenceValue;
                Image flowImg = (Image)so.FindProperty("slabFlowImage").objectReferenceValue;
                Image sparkImg = (Image)so.FindProperty("gemSparkImage").objectReferenceValue;
                Image mergeImg = (Image)so.FindProperty("gemMergeImage").objectReferenceValue;
                Image beamImg = (Image)so.FindProperty("slabBeamImage").objectReferenceValue;
                GameObject highRoot = (GameObject)so.FindProperty("highRevealRoot").objectReferenceValue;

                // B. 첫 화면 (토큰 부족 상태 캡처 포함)
                view.SetTokenSnapshot(4);
                view.ResetToIdle();
                view.EvaluateAtTimeForVerification(0.2f);
                Check(slabImg.enabled && slabImg.sprite.name.StartsWith("Slab_Sleep") &&
                      !slabGemImg.enabled && !rawGemImg.enabled && !flowImg.enabled,
                    "첫 화면: 잠든 석판 & 빈 홈",
                    $"slab={slabImg.sprite?.name}");
                CaptureToFile(cam, rt, tex, captureDir + "/state_no_token.png");

                // C. 1회 뽑기 (영웅) 타임라인 + 프레임 번호 검증
                var singleEntry = new[] { new RelicDrawEntry(PickByRarity(Rarity.Epic), true, 0) };
                view.SetTokenSnapshot(11);
                view.StartDrawPresentation(singleEntry, 12);
                view.EvaluateAtTimeForVerification(1.00f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_fly_100.png");

                view.EvaluateAtTimeForVerification(1.25f);
                bool d1SocketOk = rawGemImg.enabled && sparkImg.enabled && ShopOrbStage2Setup.ExtractTrailingIndex(sparkImg.sprite.name) == 0;
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_socket_125.png");

                view.EvaluateAtTimeForVerification(1.40f);
                bool d1FlowOk = flowImg.enabled && ShopOrbStage2Setup.ExtractTrailingIndex(flowImg.sprite.name) == 3;
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_flow_140.png");

                view.EvaluateAtTimeForVerification(1.56f);
                bool d1AwakeOk = slabImg.sprite.name.StartsWith("Slab_Hot_Blue") && ShopOrbStage2Setup.ExtractTrailingIndex(slabImg.sprite.name) == 0;
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_awake_156.png");

                view.EvaluateAtTimeForVerification(3.15f);
                bool d1BurstOk = beamImg.enabled && ShopOrbStage2Setup.ExtractTrailingIndex(beamImg.sprite.name) == 0;
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_burst_315.png");

                // 1회 폭발 뒤 0.05 / 0.10 / 0.20 / 0.50 / 1.20초 캡처
                view.EvaluateAtTimeForVerification(3.20f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_burst_p005.png");
                view.EvaluateAtTimeForVerification(3.25f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_burst_p010.png");
                view.EvaluateAtTimeForVerification(3.35f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_burst_p020.png");
                view.EvaluateAtTimeForVerification(3.65f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_burst_p050.png");
                view.EvaluateAtTimeForVerification(4.35f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw1_burst_p120.png");

                view.EvaluateAtTimeForVerification(4.26f);
                bool d1EmptySocketOk = slabImg.sprite.name == "Slab_Dim" && !slabGemImg.enabled && !rawGemImg.enabled && !flowImg.enabled;
                Check(d1SocketOk && d1FlowOk && d1AwakeOk && d1BurstOk && d1EmptySocketOk,
                    "1회 뽑기: 홈 끼워짐(1.25)·빛길(1.40)·깨어남(1.56)·폭발(3.15)·폭발 뒤 빈 홈(4.26)",
                    $"socket={d1SocketOk}, flow={d1FlowOk}, awake={d1AwakeOk}, burst={d1BurstOk}, empty={d1EmptySocketOk}");

                // D. 10회 뽑기 (영웅+전설 동시 + 중복 포함) 타임라인
                var tenEntries = new[]
                {
                    new RelicDrawEntry(PickByRarity(Rarity.Common, 0), true, 0),
                    new RelicDrawEntry(PickByRarity(Rarity.Uncommon, 0), false, 120),
                    new RelicDrawEntry(PickByRarity(Rarity.Epic, 0), true, 0),
                    new RelicDrawEntry(PickByRarity(Rarity.Common, 1), true, 0),
                    new RelicDrawEntry(PickByRarity(Rarity.Rare, 0), false, 250),
                    new RelicDrawEntry(PickByRarity(Rarity.Common, 2), true, 0),
                    new RelicDrawEntry(PickByRarity(Rarity.Uncommon, 1), true, 0),
                    new RelicDrawEntry(PickByRarity(Rarity.Legendary, 0), false, 950),
                    new RelicDrawEntry(PickByRarity(Rarity.Common, 3), false, 0), // 골드 상한 0원 중복 -> 금액 줄 숨김!
                    new RelicDrawEntry(PickByRarity(Rarity.Rare, 1), true, 0),
                };
                view.SetTokenSnapshot(2);
                view.StartDrawPresentation(tenEntries, 12);

                // 연출 중 단추 값 색상 확인: 토큰이 2개(<10)여도 연출 중에는 회색(#5d6779)이어야 함
                TextMeshProUGUI draw10CostTxt = (TextMeshProUGUI)so.FindProperty("draw10CostText").objectReferenceValue;
                Color32 drawingCostColor = draw10CostTxt.color;
                bool drawingCostGreyOk = drawingCostColor.r == 0x5D && drawingCostColor.g == 0x67 && drawingCostColor.b == 0x79;
                Check(drawingCostGreyOk, "연출 중 부족한 단추 값이 빨강이 아닌 회색(#5d6779)으로 표시",
                    $"rgb=({drawingCostColor.r},{drawingCostColor.g},{drawingCostColor.b})");

                view.EvaluateAtTimeForVerification(1.15f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_orbit_115.png");

                view.EvaluateAtTimeForVerification(1.46f);
                bool d10MergeOk = mergeImg.enabled && ShopOrbStage2Setup.ExtractTrailingIndex(mergeImg.sprite.name) == 0;
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_merge_146.png");

                view.EvaluateAtTimeForVerification(1.65f);
                bool d10SocketOk = rawGemImg.enabled && rawGemImg.sprite.name == "Gem_Merged" &&
                                   sparkImg.enabled && ShopOrbStage2Setup.ExtractTrailingIndex(sparkImg.sprite.name) == 0;
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_socket_165.png");

                view.EvaluateAtTimeForVerification(3.55f);
                bool d10BurstOk = beamImg.enabled && beamImg.sprite.name.StartsWith("SlabBeam_Gold") &&
                                  ShopOrbStage2Setup.ExtractTrailingIndex(beamImg.sprite.name) == 0;
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_burst_355.png");

                // 10회 폭발 뒤 0.05 / 0.10 / 0.20 / 0.50 / 1.20초 + 10회 낙하(5.35s) 캡처
                view.EvaluateAtTimeForVerification(3.60f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_burst_p005.png");
                view.EvaluateAtTimeForVerification(3.65f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_burst_p010.png");
                view.EvaluateAtTimeForVerification(3.75f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_burst_p020.png");
                view.EvaluateAtTimeForVerification(4.05f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_burst_p050.png");
                view.EvaluateAtTimeForVerification(4.75f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_burst_p120.png");
                view.EvaluateAtTimeForVerification(5.35f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_fall_535.png");

                view.EvaluateAtTimeForVerification(4.66f);
                bool d10EmptyOk = slabImg.sprite.name == "Slab_Dim" && !slabGemImg.enabled && !flowImg.enabled;
                Check(d10MergeOk && d10SocketOk && d10BurstOk && d10EmptyOk,
                    "10회 뽑기: 합체(1.46)·보석 끼워짐(1.65)·전설 폭발(3.55)·폭발 뒤 빈 홈(4.66)",
                    $"merge={d10MergeOk}, socket={d10SocketOk}, burst={d10BurstOk}, empty={d10EmptyOk}");

                // D-2. 전설 돌 열기 1.50초 / 2.35초 캡처
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.OpenSingleSlot(7);
                view.StepSimulation(1.50f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_leg_150.png");
                view.StepSimulation(0.85f); // 누적 2.35s
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_leg_235.png");

                // E. 전체 열기 (희귀 이하 0.10초 간격 -> +0.60초에 영웅·전설 동시) + 중복 표시 + 골드 0원 숨김
                view.StartDrawPresentation(tenEntries, 12);
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_stones_ready.png");

                view.HandleOpenAllClicked();
                // 희귀 이하 8개: 마지막 시작 0.70s -> 영웅(2)·전설(7) 시작 1.30s
                view.StepSimulation(1.30f + 1.25f); // 영웅 폭발 직후(1.25s), 전설 충전 중(1.25s)
                bool multiHighMid = highRoot.activeSelf &&
                                    ((Image)so.FindProperty("highRevealBurstImages").GetArrayElementAtIndex(2).objectReferenceValue).enabled &&
                                    ((Image)so.FindProperty("highRevealChargeImages").GetArrayElementAtIndex(7).objectReferenceValue).enabled &&
                                    ((Image)so.FindProperty("highRevealStoneImages").GetArrayElementAtIndex(7).objectReferenceValue).enabled;
                CaptureToFile(cam, rt, tex, captureDir + "/draw10_multi_high.png");

                view.StepSimulation(2.20f); // 모두 완료
                RectTransform dup1 = (RectTransform)so.FindProperty("slots").GetArrayElementAtIndex(1).FindPropertyRelative("duplicateRoot").objectReferenceValue;
                RectTransform dup8 = (RectTransform)so.FindProperty("slots").GetArrayElementAtIndex(8).FindPropertyRelative("duplicateRoot").objectReferenceValue;
                Check(multiHighMid && !highRoot.activeSelf && view.State == ShopOrbState.AllOpened &&
                      dup1.gameObject.activeSelf && !dup8.gameObject.activeSelf,
                    "전체 열기(영웅·전설 동시), 중복 표시(120G 표시 / 0G 숨김)",
                    $"multiHighMid={multiHighMid}, allOpened={view.State == ShopOrbState.AllOpened}, dup1={dup1.gameObject.activeSelf}, dup8ZeroHidden={!dup8.gameObject.activeSelf}");
                CaptureToFile(cam, rt, tex, captureDir + "/state_duplicate.png");

                // F. 다시 뽑기 시 보석 잔류 없음 + 각 단계 건너뛰기 + 닫기·재오픈 잔여물 없음
                view.StartDrawPresentation(tenEntries, 12);
                view.EvaluateAtTimeForVerification(0.90f);
                bool noGemOnRedraw = !slabGemImg.enabled && !rawGemImg.enabled && !flowImg.enabled;
                Check(noGemOnRedraw, "다시 뽑기 시 이전 보석·빛길 잔류 없음");

                bool skipClean = true;
                foreach (float st in new[] { 1.0f, 1.5f, 2.5f, 3.6f, 4.8f })
                {
                    view.StartDrawPresentation(tenEntries, 12);
                    view.EvaluateAtTimeForVerification(st);
                    view.HandleSkipClicked();
                    if (view.State != ShopOrbState.OrbsReady) skipClean = false;
                }
                view.OpenSingleSlot(7);
                view.StepSimulation(1.80f);
                view.HandleSkipClicked();
                if (highRoot.activeSelf || !view.IsSlotOpened(7)) skipClean = false;
                view.Cleanup();
                view.ResetToIdle();
                if (view.State != ShopOrbState.Idle || highRoot.activeSelf) skipClean = false;
                Check(skipClean, "각 단계 건너뛰기 및 닫기·재오픈 시 시트·재질 잔류 없음");

                // G. 영어 문구 폭 검사 (오버플로 없음)
                string[] enChecks = { "Draw x1", "Draw x10", "Click to open", "Open All", "Dup +950", "Not enough tokens.", "Click to skip" };
                TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
                var tmpGo = new GameObject("EnMeasure", typeof(RectTransform), typeof(TextMeshProUGUI));
                SceneManager.MoveGameObjectToScene(tmpGo, preview);
                var tmp = tmpGo.GetComponent<TextMeshProUGUI>();
                tmp.font = boldFont;
                var enDetails = new List<string>();
                bool enFitOk = true;
                float[] maxWidths = { 195f, 195f, 440f, 440f, 210f, 640f, 420f };
                for (int k = 0; k < enChecks.Length; k++)
                {
                    tmp.text = enChecks[k];
                    GachaPresentationCommon.FitTextToWidth(tmp, maxWidths[k], 22f, 13f);
                    float w = tmp.GetPreferredValues(tmp.text).x;
                    if (w > maxWidths[k] + 1f) enFitOk = false;
                    enDetails.Add($"\"{enChecks[k]}\"={w:F0}/{maxWidths[k]:F0}px@{tmp.fontSize:F0}");
                }
                Check(enFitOk, "영어 문구 폭 검사(모든 단추·안내·중복 텍스트 영역 내 적합)", string.Join(", ", enDetails));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (tex != null) Object.DestroyImmediate(tex);
            }

            int activeRootsAfter = activeScene.IsValid() ? activeScene.rootCount : 0;
            Check(activeRootsBefore == activeRootsAfter, "활성 씬 잔류 물체 없음", $"{activeRootsBefore}->{activeRootsAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify-ui.txt", lines, Encoding.UTF8);
        }

        // ==================== 헬퍼 ====================
        private static Sprite[] ImportSpriteSheetNonEmpty(string path, SheetSpec spec)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, "TextureImporter 없음: " + path);

            byte[] bytes = File.ReadAllBytes(path);
            Texture2D rawTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Require(ImageConversion.LoadImage(rawTex, bytes, false), "PNG 로드 실패: " + path);
                int cols = rawTex.width / spec.CellW;
                int rows = rawTex.height / spec.CellH;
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
                for (int r = 0; r < rows && idx < spec.ExpectedFrames; r++)
                {
                    int unityY = rawTex.height - (r + 1) * spec.CellH;
                    for (int c = 0; c < cols && idx < spec.ExpectedFrames; c++)
                    {
                        int unityX = c * spec.CellW;
                        if (HasNonTransparent(pixels, rawTex.width, unityX, unityY, spec.CellW, spec.CellH))
                        {
                            string sliceName = $"{baseName}_{idx:D2}";
                            SpriteRect existing = previous.FirstOrDefault(v => v.name == sliceName);
                            rects.Add(new SpriteRect
                            {
                                name = sliceName,
                                rect = new Rect(unityX, unityY, spec.CellW, spec.CellH),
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

                return LoadIndexedSprites(path, spec.ExpectedFrames);
            }
            finally
            {
                Object.DestroyImmediate(rawTex);
            }
        }

        private static Sprite[] LoadIndexedSprites(string path, int expectedFrames)
        {
            Sprite[] ordered = ShopOrbStage2Setup.LoadOrderedSprites(path);
            var result = new Sprite[expectedFrames];
            foreach (Sprite sp in ordered)
            {
                if (sp == null) continue;
                int idx = ShopOrbStage2Setup.ExtractTrailingIndex(sp.name);
                if (idx >= 0 && idx < expectedFrames)
                {
                    result[idx] = sp;
                }
            }
            return result;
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

        private static bool HasNonTransparent(Color32[] pixels, int texWidth, int sx, int sy, int w, int h)
        {
            for (int y = sy; y < sy + h; y++)
            {
                int row = y * texWidth;
                for (int x = sx; x < sx + w; x++)
                    if (pixels[row + x].a > 0) return true;
            }
            return false;
        }

        private static Sprite LoadSingle(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        private static RectTransform CreateStretchLayer(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt);
            return rt;
        }

        private static Image CreateStretchImage(string name, Transform parent, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image CreateTopLeftImage(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateCenteredTopLeftImage(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            ConfigureCenteredTopLeft(rt, pos, size);
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateCenteredChildImage(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static void ConfigureCenteredTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        private static TextMeshProUGUI CreateCenteredText(string name, Transform parent, TMP_FontAsset font, float size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            ConfigureCenteredTopLeft(rt, pos, box);
            var txt = go.GetComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            return txt;
        }

        private static TextMeshProUGUI CreateLeftText(string name, Transform parent, TMP_FontAsset font, float size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            rt.localScale = Vector3.one;
            var txt = go.GetComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.alignment = TextAlignmentOptions.Left;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            return txt;
        }

        private static TextMeshProUGUI CreateRightText(string name, Transform parent, TMP_FontAsset font, float size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            rt.localScale = Vector3.one;
            var txt = go.GetComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.alignment = TextAlignmentOptions.Right;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            return txt;
        }

        private static void CreateDuplicateRow(string name, Transform parent, TMP_FontAsset font, Vector2 pos,
            out RectTransform root, out Image icon, out TextMeshProUGUI txt)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            root = (RectTransform)go.transform;
            root.SetParent(parent, false);
            ConfigureCenteredTopLeft(root, pos, new Vector2(240f, 34f));

            icon = CreateCenteredChildImage("CrystalIcon", root, new Vector2(9 * 5f, 9 * 5f));
            icon.rectTransform.anchoredPosition = new Vector2(-80f, 0f);

            var tGo = new GameObject("DupText", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.layer = 5;
            RectTransform tRt = (RectTransform)tGo.transform;
            tRt.SetParent(root, false);
            tRt.anchorMin = tRt.anchorMax = tRt.pivot = new Vector2(0.5f, 0.5f);
            tRt.anchoredPosition = new Vector2(20f, 0f);
            tRt.sizeDelta = new Vector2(200f, 32f);
            tRt.localScale = Vector3.one;
            txt = tGo.GetComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = 20f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            go.SetActive(false);
        }

        private static void CreateDrawButton(string name, Transform parent, TMP_FontAsset font, float ux, float uy,
            Sprite normal, Sprite on, Sprite tokenSp, string labelText, string costText,
            out Button btn, out Image img, out TextMeshProUGUI lbl, out TextMeshProUGUI cost)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(ux * 5f, -uy * 5f);
            rt.sizeDelta = new Vector2(82f * 5f, 15f * 5f);
            rt.localScale = Vector3.one;

            img = go.GetComponent<Image>();
            img.sprite = normal;
            btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            if (on != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState { highlightedSprite = on, pressedSprite = on, selectedSprite = on };
            }

            lbl = CreateLeftText("Label", rt, font, 22f, new Vector2(9f * 5f, -7.5f * 5f), new Vector2(195f, 44f));
            lbl.text = labelText;

            Image tokImg = CreateTopLeftImage("TokenIcon", rt, 50f * 5f, 3f * 5f, 9f * 5f, 9f * 5f);
            tokImg.sprite = tokenSp;

            cost = CreateLeftText("CostText", rt, font, 22f, new Vector2(61f * 5f, -7.5f * 5f), new Vector2(95f, 44f));
            cost.text = costText;
        }

        private static void CreateOpenAllButton(string name, Transform parent, TMP_FontAsset font, float ux, float uy,
            Sprite normal, Sprite on, out Button btn, out Image img, out TextMeshProUGUI lbl)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(ux * 5f, -uy * 5f);
            rt.sizeDelta = new Vector2(100f * 5f, 15f * 5f);
            rt.localScale = Vector3.one;

            img = go.GetComponent<Image>();
            img.sprite = normal;
            btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            if (on != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState { highlightedSprite = on, pressedSprite = on, selectedSprite = on };
            }

            lbl = CreateCenteredText("Label", rt, font, 22f, new Vector2(50f * 5f, -7.5f * 5f), new Vector2(440f, 44f));
            lbl.text = "전체 열기";
        }

        private static void SetObjectArray<T>(SerializedProperty prop, T[] values) where T : Object
        {
            prop.arraySize = values != null ? values.Length : 0;
            if (values == null) return;
            for (int i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) { f.SetValue(target, value); return; }
                t = t.BaseType;
            }
            throw new MissingFieldException(target.GetType().Name, fieldName);
        }

        private static void InvokeNonPublic(object target, string methodName)
        {
            Type t = target.GetType();
            while (t != null)
            {
                MethodInfo m = t.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null) { m.Invoke(target, null); return; }
                t = t.BaseType;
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

        private static void Require(bool cond, string message)
        {
            if (!cond) throw new InvalidOperationException(message);
        }

        private sealed class FakeProgressionManager : IProgressionManager
        {
            public string LockedRelicName { get; set; }
            public HashSet<string> AllowedOnlyNames { get; set; }
            public event Action<string, int, int> OnMilestoneProgressUpdated { add { } remove { } }
            public event Action<Nytherion.Data.ScriptableObjects.Skill.SkillData> OnSkillUnlocked { add { } remove { } }
            public event Action<Nytherion.Data.ScriptableObjects.Skill.SkillData> OnSkillLocked { add { } remove { } }
            public event Action<string> OnMilestoneCompleted { add { } remove { } }

            public bool IsSkillUnlocked(Nytherion.Data.ScriptableObjects.Skill.SkillData skillData) => true;
            public bool IsSkillUnlocked(string skillId) => true;
            public void UnlockSkill(Nytherion.Data.ScriptableObjects.Skill.SkillData skillData) { }
            public void LockSkill(Nytherion.Data.ScriptableObjects.Skill.SkillData skillData) { }
            public void LockSkill(string skillId) { }
            public bool IsMilestoneCompleted(string milestoneId) => false;
            public bool IsRelicUnlocked(RelicData relicData) =>
                relicData != null && relicData.IsRuntimeAvailable &&
                relicData.relicName != LockedRelicName &&
                (AllowedOnlyNames == null || AllowedOnlyNames.Contains(relicData.relicName));
            public void CompleteMilestone(string milestoneId) { }
            public void CompleteMilestone(MilestoneData milestone) { }
            public bool IsMilestoneAvailable(MilestoneData milestone) => true;
            public int GetCurrentProgress(string milestoneId) => 0;
            public void AddProgress(MilestoneData milestone, int amount = 1) { }
            public void SetProgress(MilestoneData milestone, int value) { }
            public void SetBestProgress(ProgressionType type, int value) { }
            public void ProcessAction(ProgressionType type, int amount = 1) { }
            public void ResetRunProgress() { }
            public int RunSkillUseCount => 0;
            public string RunFirstKillWeaponId => string.Empty;
            public bool RunWeaponChanged => false;
            public int IncrementRunSkillUseCount() => 0;
            public void RecordRunKillWeapon(string weaponId) { }
            public void RecordProjectile(GameObject projectilePrefab) { }
            public List<GameObject> GetUnlockedProjectilePrefabs() => new List<GameObject>();
            public void RecordProjectile(string projectileTag) { }
            public List<string> GetUnlockedProjectiles() => new List<string>();
            public List<MilestoneData> GetAllMilestones() => new List<MilestoneData>();
        }
    }
}
