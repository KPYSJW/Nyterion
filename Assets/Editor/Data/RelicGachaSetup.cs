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
    public static class RelicGachaSetup
    {
        private const string ArtDir = "Assets/Nytherion/Art/UI/Relics/Gacha";
        private const string ShopOrbDir = "Assets/Nytherion/Art/UI/Shop/Orb";
        private const string ShopRevealDir = "Assets/Nytherion/Art/UI/Shop/Reveal";
        private const string RelicWindowDir = "Assets/Nytherion/Art/UI/Relics/Window";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RelicDbPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string RelicGachaTablePath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/RelicGachaTable.asset";
        private const string DismantleRewardsPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDismantleRewards.asset";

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

        [MenuItem("Tools/Nytherion/RelicGacha/유물 뽑기 에셋 임포트 및 씬 증분 추가")]
        public static void ApplyIncremental()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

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

                // 장비 상점 ShopCanvas와 동일하게 정렬 순서 520 및 Raycaster 적용
                Canvas panelCanvas = panelGo.GetComponent<Canvas>();
                if (panelCanvas == null)
                {
                    panelCanvas = panelGo.AddComponent<Canvas>();
                }
                panelCanvas.overrideSorting = true;
                panelCanvas.sortingOrder = 520;
                panelCanvas.additionalShaderChannels =
                    AdditionalCanvasShaderChannels.TexCoord1 |
                    AdditionalCanvasShaderChannels.Normal |
                    AdditionalCanvasShaderChannels.Tangent;
                if (panelGo.GetComponent<GraphicRaycaster>() == null)
                {
                    panelGo.AddComponent<GraphicRaycaster>();
                }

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
                ("ui.relic_gacha.return_hint", "빈 곳을 클릭하면 처음으로", "Click empty space to go back"),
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

            // 1. Backdrop (#0b0e16, 알파 0.94, 결과 화면 빈 곳 클릭 복귀용 Button)
            Image backdrop = CreateStretchImage("Backdrop", rootRect, new Color(11f / 255f, 14f / 255f, 22f / 255f, 0.94f), true);
            Button backdropBtn = backdrop.gameObject.AddComponent<Button>();
            backdropBtn.targetGraphic = backdrop;
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.navigation = new Navigation { mode = Navigation.Mode.None };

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
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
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

        private static void Require(bool cond, string message)
        {
            if (!cond) throw new InvalidOperationException(message);
        }

    }
}
