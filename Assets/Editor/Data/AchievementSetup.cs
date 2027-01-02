using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Relics;
using Nytherion.Services;
using Nytherion.UI.Progression;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nytherion.Editor
{
    /// <summary>업적 14종 에셋 생성·진열장 UI/알림/키 안내 HUD 구성·검증·캡처를 수행한다.</summary>
    public static class AchievementSetup
    {
        public const string SetupMenuPath = "Tools/Nytherion/Progression/업적 14종 및 진열장 UI 적용";

        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string SourceCabinetSpritesDir = "C:/Users/kyung/Desktop/ArtDrafts/WindowSize/Final/Achievement";
        private const string SceneBackupPath = "C:/Users/kyung/Desktop/ArtDrafts/AchievementUI/Backup_Original/Scene/GameScene.unity";
        private const string DataRoot = "Assets/Nytherion/Data/ScriptableObjects/";
        private const string AchievementsFolder = DataRoot + "Progression/Achievements";
        private const string MilestoneDatabasePath = DataRoot + "Progression/MilestoneDatabase.asset";
        private const string RelicsRoot = DataRoot + "Relics/";
        private const string CabinetArtRoot = "Assets/Nytherion/Art/UI/Progression/Cabinet/";
        private const string KeyGuideArtRoot = "Assets/Nytherion/Art/UI/HUD/KeyGuide/";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string SilhouetteShaderPath = "Assets/Shaders/UI_Silhouette.shader";
        private const string SilhouetteMaterialPath = "Assets/Shaders/UI_Silhouette.mat";
        private const string MilestoneSlotPrefabPath = "Assets/Prefabs/UI/Progression/MilestoneSlot.prefab";
        private const string MilestoneControllerPrefabPath = "Assets/Prefabs/Infrastructure/Managers/MilestoneUIController.prefab";
        private const string KeyGuidePrefabPath = "Assets/Prefabs/UI/HUD/KeyGuideHUD.prefab";
        public const int ProgressionSortingOrder = 400;
        private const AdditionalCanvasShaderChannels DefaultAdditionalShaderChannels =
            AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

        // 진열장 6배 배치 상수 (창 크기 1590x876, 1도트=6px, 화면 1920x1080 가운데)
        private static readonly Vector2 ReferenceScreenSize = new Vector2(1920f, 1080f);
        private static readonly Vector2 CabinetSize = new Vector2(1590f, 876f);
        private static readonly Vector2 SlotSize = new Vector2(210f, 270f);
        private static readonly Vector2 LightPos = new Vector2(6f, -6f);
        private static readonly Vector2 LightSize = new Vector2(198f, 198f);
        private static readonly Vector2 StandPos = new Vector2(30f, -150f);
        private static readonly Vector2 StandSize = new Vector2(150f, 54f);
        private static readonly Vector2 StandBarPos = new Vector2(48f, -174f);
        private static readonly Vector2 StandBarSize = new Vector2(114f, 24f);
        private static readonly Vector2 StandBarFillPos = new Vector2(6f, -6f);
        private static readonly Vector2 StandBarFillSize = new Vector2(102f, 12f);
        private static readonly Vector2 IconSize = new Vector2(96f, 96f);
        private static readonly Vector2 PlatePos = new Vector2(0f, -210f);
        private static readonly Vector2 PlateSize = new Vector2(210f, 60f);

        private static readonly Color32 HeaderTitleColor = new Color32(255, 240, 208, 255);    // #fff0d0
        private static readonly Color32 HeaderCountColor = new Color32(255, 216, 132, 255);    // #ffd884
        private static readonly Color32 SlotSilhouetteColor = new Color32(74, 56, 44, 255);    // #4a382c
        private static readonly Color32 SlotTitleInProgColor = new Color32(224, 208, 184, 255);// #e0d0b8
        private static readonly Color32 DetailSilhouetteColor = new Color32(106, 84, 68, 255); // #6a5444
        private static readonly Color32 DetailNameColor = new Color32(240, 228, 208, 255);     // #f0e4d0
        private static readonly Color32 DetailDescColor = new Color32(192, 168, 140, 255);     // #c0a88c
        private static readonly Color32 DetailProgressColor = new Color32(240, 228, 208, 255); // #f0e4d0
        private static readonly Color32 DetailRewardHdrColor = new Color32(192, 168, 140, 255);// #c0a88c
        private static readonly Color32 DetailRewardValColor = new Color32(232, 180, 104, 255);// #e8b468

        private static readonly Vector2[] OutlineOffsets = BuildOutlineOffsets();

        private static Vector2[] BuildOutlineOffsets()
        {
            var list = new List<Vector2>(12);
            int[] steps = { -6, -3, 0, 3, 6 };
            foreach (int u in steps)
            {
                foreach (int w in steps)
                {
                    if (Mathf.Max(Mathf.Abs(u), Mathf.Abs(w)) == 6 && Mathf.Abs(u) + Mathf.Abs(w) <= 9)
                    {
                        // 화면 좌표 w(아래로 +) -> Unity UI anchoredPosition y(위로 +)이므로 -w
                        list.Add(new Vector2(u, -w));
                    }
                }
            }
            return list.ToArray();
        }

        private readonly struct AchievementSpec
        {
            public readonly string Id;
            public readonly string TitleKr;
            public readonly string TitleEn;
            public readonly string ConditionKr;
            public readonly string ConditionEn;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly int Target;
            public readonly ProgressionType Type;
            public readonly string RelicRelativePath;
            public readonly string TargetEnemyPath;

            public AchievementSpec(
                string id,
                string titleKr,
                string titleEn,
                string conditionKr,
                string conditionEn,
                string descriptionKr,
                string descriptionEn,
                int target,
                ProgressionType type,
                string relicRelativePath,
                string targetEnemyPath = null)
            {
                Id = id;
                TitleKr = titleKr;
                TitleEn = titleEn;
                ConditionKr = conditionKr;
                ConditionEn = conditionEn;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                Target = target;
                Type = type;
                RelicRelativePath = relicRelativePath;
                TargetEnemyPath = targetEnemyPath;
            }
        }

        private static readonly AchievementSpec[] Specs =
        {
            new AchievementSpec(
                "achv_boss_knight", "첫 관문", "First Gate",
                "기사 처치", "Defeat Knight",
                "보스 기사를 처치한다.", "Defeat the boss Knight.",
                1, ProgressionType.DefeatBoss, "SkillRelics/Mandrake",
                DataRoot + "Enemy/Boss_Knight.asset"),
            new AchievementSpec(
                "achv_boss_demon_slime", "불길을 넘어", "Through Fire",
                "데몬 슬라임 처치", "Slay Demon Slime",
                "보스 데몬 슬라임을 처치한다.", "Defeat the boss Demon Slime.",
                1, ProgressionType.DefeatBoss, "SkillRelics/SlimeSpecimen",
                DataRoot + "Enemy/Boss_DemonSlime.asset"),
            new AchievementSpec(
                "achv_boss_witch", "마녀 사냥", "Witch Hunt",
                "마녀 처치", "Defeat Witch",
                "보스 마녀를 처치한다.", "Defeat the boss Witch.",
                1, ProgressionType.DefeatBoss, "SkillRelics/Meteorite",
                "Assets/Boss_Witch.asset"),
            new AchievementSpec(
                "achv_boss_game_master", "마지막 판", "Final Round",
                "게임 마스터 처치", "Slay Game Master",
                "최종 보스 게임 마스터를 처치한다.", "Defeat the final boss Game Master.",
                1, ProgressionType.DefeatBoss, "SkillRelics/ScrollofShadowClone",
                DataRoot + "Enemy/Boss_GameMaster.asset"),
            new AchievementSpec(
                "achv_kill_300", "사냥꾼", "Hunter",
                "적 300마리 처치", "Slay 300 enemies",
                "적을 누적 300마리 처치한다.", "Defeat a total of 300 enemies.",
                300, ProgressionType.KillEnemy, "SkillRelics/AncientSkull"),
            new AchievementSpec(
                "achv_statue_trial", "시련 완수", "Trial Complete",
                "석상 시련 끝까지", "Beat Statue Trial",
                "석상 시련에서 마지막 단계까지 모두 클리어한다.", "Complete all stages of a Statue Trial to the very end.",
                1, ProgressionType.CompleteStatueTrial, "SkillRelics/Rooti"),
            new AchievementSpec(
                "achv_crystal_defense", "파수꾼", "Guardian",
                "수정 지켜내기", "Defend Crystal",
                "수정 방어전에서 수정을 파괴되지 않게 끝까지 지켜낸다.", "Successfully defend the Crystal in a Crystal Defense encounter.",
                1, ProgressionType.CompleteCrystalDefense, "CombatUtility/FryingPan"),
            new AchievementSpec(
                "achv_skill_run_100", "주문 난사", "Barrage",
                "한 판에 스킬 100회", "100 skills (1 run)",
                "한 판 동안 스킬을 100회 사용한다.", "Successfully use skills 100 times in a single run.",
                100, ProgressionType.UseSkillInRun, "SkillRelics/FossilClam"),
            new AchievementSpec(
                "achv_set_6", "짝 맞추기", "Set Master",
                "같은 세트 유물 6개", "6 same-set relics",
                "같은 시너지 세트의 유물을 동시에 6개 장착한다.", "Equip 6 relics belonging to the same set at once.",
                6, ProgressionType.MaxEquippedSameSetRelics, "BuildRelics/PuzzleCube"),
            new AchievementSpec(
                "achv_relic_15", "빈틈없이", "Full Board",
                "유물 15개 장착", "Equip 15 relics",
                "유물 보드에 유물을 동시에 15개 장착한다.", "Equip 15 relics on the relic board at once.",
                15, ProgressionType.MaxEquippedRelics, "CombatUtility/Fractal"),
            new AchievementSpec(
                "achv_low_health_boss", "벼랑 끝", "On the Brink",
                "체력 10%로 보스 처치", "Boss at 10% HP",
                "생존한 상태로 체력이 최대 체력의 10% 이하일 때 보스를 처치한다.", "Defeat any boss while alive at 10% or less of max health.",
                1, ProgressionType.DefeatBossLowHealth, "SkillRelics/Lifesteal"),
            new AchievementSpec(
                "achv_no_hit_boss", "무상처", "Untouched",
                "맞지 않고 보스 처치", "No-hit boss clear",
                "보스 등장부터 사망까지 체력·보호막 피해를 한 번도 받지 않고 처치한다.", "Defeat any boss without taking health or shield damage from spawn to defeat.",
                1, ProgressionType.DefeatBossNoHit, "CombatUtility/GaleRing"),
            new AchievementSpec(
                "achv_no_relic_knight", "빈손", "Bare-Handed",
                "유물 없이 기사 처치", "Relicless Knight",
                "기사 등장부터 사망까지 보드에 유물을 하나도 장착하지 않고 처치한다.", "Defeat the Knight with 0 relics equipped on the board from start to finish.",
                1, ProgressionType.DefeatKnightNoRelic, "SkillRelics/GravityStone",
                DataRoot + "Enemy/Boss_Knight.asset"),
            new AchievementSpec(
                "achv_one_weapon_clear", "한 우물", "One Weapon",
                "한 무기로 끝까지", "One-weapon clear",
                "한 판 동안 처음 적을 처치한 무기 종류만 장착한 채 게임 마스터를 처치한다.", "Defeat the Game Master while keeping the same weapon type equipped for every enemy kill in the run.",
                1, ProgressionType.ClearWithOneWeapon, "CombatUtility/GiantDrum",
                DataRoot + "Enemy/Boss_GameMaster.asset"),
        };

        private static readonly string[] CabinetSpriteFiles =
        {
            CabinetArtRoot + "Cabinet_Base.png",
            CabinetArtRoot + "Cabinet_Light.png",
            CabinetArtRoot + "Cabinet_Stand.png",
            CabinetArtRoot + "Cabinet_Stand_Done.png",
            CabinetArtRoot + "Cabinet_StandBar.png",
            CabinetArtRoot + "Cabinet_StandBarFill.png",
            CabinetArtRoot + "Cabinet_Plate.png",
            CabinetArtRoot + "Cabinet_Plate_Done.png",
            CabinetArtRoot + "Cabinet_DetailIcon.png",
            CabinetArtRoot + "Cabinet_DetailBar.png",
            CabinetArtRoot + "Cabinet_DetailBarFill.png",
            CabinetArtRoot + "Toast.png",
            CabinetArtRoot + "Toast_Done.png",
            CabinetArtRoot + "Toast_Slot.png",
            CabinetArtRoot + "Toast_Slot_Done.png",
            CabinetArtRoot + "Toast_Bar.png",
            CabinetArtRoot + "Toast_BarFill.png",
            KeyGuideArtRoot + "KeyGuide_Progression.png",
            KeyGuideArtRoot + "KeyGuide_Relic.png",
        };

        [MenuItem(SetupMenuPath)]
        public static void Apply()
        {
            var report = new StringBuilder();
            bool passed = true;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[AchievementSetup] 플레이 모드 중이어서 씬과 에셋을 건드리지 않음");
                return;
            }

            // 1. 스프라이트 임포트 설정 (진열장 11종은 확인·갱신, 토스트·키 안내는 기존 그대로 로드)
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var sprites = new Dictionary<string, Sprite>();
            report.AppendLine("[임포트 설정]");
            foreach (string path in CabinetSpriteFiles)
            {
                if (!File.Exists(path))
                    throw new FileNotFoundException("업적 진열장/키 안내 PNG 파일이 없습니다.", path);

                string fn = Path.GetFileName(path);
                bool isCabinetPart = fn.StartsWith("Cabinet_", StringComparison.OrdinalIgnoreCase);
                Sprite sprite;
                if (isCabinetPart)
                {
                    sprite = ConfigureAndLoadSprite(path, out string summary, out bool ok);
                    if (!ok || sprite == null) passed = false;
                    report.AppendLine($"  - {fn}: {summary}");
                }
                else
                {
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (sprite == null) passed = false;
                    report.AppendLine($"  - {fn}: 기존 유지 로드");
                }
                sprites[path] = sprite;
            }

            // 2. 실루엣 재질·폰트 로드 (기존 에셋 유지)
            Material silhouetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath) ?? EnsureSilhouetteMaterial();
            if (silhouetteMaterial == null) passed = false;

            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            if (boldFont == null || regularFont == null)
                throw new InvalidOperationException("Galmuri11 TMP 폰트 에셋을 찾지 못했습니다.");

            // 3. MilestoneSlot.prefab만 새 크기(210x270)로 갱신 (업적 데이터·토스트·키 안내·컨트롤러 프리팹은 건드리지 않음)
            MilestoneSlotUI slotPrefab = BuildMilestoneSlotPrefab(sprites, silhouetteMaterial, boldFont);
            AssetDatabase.SaveAssets();

            // 4. GameScene ProgressionPanel만 갱신 (플레이 모드 아님 + isDirty=false일 때만)
            string sceneStatus = UpdateGameScene(
                sprites,
                silhouetteMaterial,
                boldFont,
                regularFont,
                slotPrefab,
                null,
                out bool sceneOk);
            if (!sceneOk) passed = false;

            report.Insert(0, (passed ? "PASS" : "FAIL") + Environment.NewLine);
            report.AppendLine($"[진열장 크기] 265x146 x 6 = {CabinetSize.x}x{CabinetSize.y}");
            report.AppendLine($"[씬 저장 상태] {sceneStatus}");

            Debug.Log("[AchievementSetup] " + report);
        }

        private static int ComputeBottomTransparentRows(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return 0;
            string texPath = AssetDatabase.GetAssetPath(sprite.texture);
            if (string.IsNullOrEmpty(texPath) || !File.Exists(texPath)) return 0;

            byte[] bytes = File.ReadAllBytes(texPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(tex, bytes, false)) return 0;
                Color32[] pixels = tex.GetPixels32();
                int width = tex.width;
                int height = tex.height;
                int bottomRows = 0;
                for (int y = 0; y < height; y++)
                {
                    bool empty = true;
                    int rowOffset = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[rowOffset + x].a > 0)
                        {
                            empty = false;
                            break;
                        }
                    }
                    if (empty) bottomRows++;
                    else break;
                }
                return bottomRows;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static string UpdateGameScene(
            Dictionary<string, Sprite> sprites,
            Material silhouetteMaterial,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            MilestoneSlotUI slotPrefab,
            GameObject keyGuidePrefab,
            out bool ok)
        {
            ok = true;
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                // 현재 열린 씬에 저장되지 않은 변경이 있으면 열지 않는다.
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    if (SceneManager.GetSceneAt(i).isDirty)
                    {
                        ok = false;
                        return "열린 씬에 저장되지 않은 변경(isDirty=true)이 있어 GameScene을 열지 않음";
                    }
                }
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid() || !scene.isLoaded)
            {
                ok = false;
                return "GameScene 로드 실패";
            }

            if (scene.isDirty)
            {
                ok = false;
                return "GameScene에 저장되지 않은 변경(isDirty=true)이 있어 수정하지 않음";
            }

            GameSceneUIRefs uiRefs = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();

            if (uiRefs == null || uiRefs.ProgressionMainPanel == null)
            {
                ok = false;
                return "GameSceneUIRefs 또는 ProgressionMainPanel을 찾을 수 없음";
            }

            // ProgressionPanel 재구성 (1920x1080 중앙 고정, LayoutGroup 없음)
            GameObject panel = uiRefs.ProgressionMainPanel;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = CabinetSize;
            panelRect.localScale = Vector3.one;
            panelRect.localRotation = Quaternion.identity;

            Image panelImage = panel.GetComponent<Image>() ?? panel.AddComponent<Image>();
            panelImage.sprite = sprites[CabinetArtRoot + "Cabinet_Base.png"];
            panelImage.color = Color.white;
            panelImage.type = Image.Type.Simple;
            panelImage.preserveAspect = false;
            panelImage.raycastTarget = true;

            if (panel.GetComponent<CanvasGroup>() == null)
                panel.AddComponent<CanvasGroup>();

            EnsureProgressionPanelCanvas(panel, scene);

            // 기존 자식 전부 정리 (책 요소, 화살표, 쪽 번호표, 기존 MilestoneTooltip 제거)
            for (int i = panel.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
            }

            // 제목 글자 가운데 (708, 57.6) Bold36 #fff0d0
            TextMeshProUGUI titleText = CreateCenteredTopLeftText(
                "TitleText", panel.transform, boldFont, 36f, HeaderTitleColor,
                new Vector2(708f, -57.6f), new Vector2(220f, 60f), "업적");

            // 달성 수 "0 / 14" 가운데 (912, 57.6) Bold36 #ffd884
            TextMeshProUGUI countText = CreateCenteredTopLeftText(
                "CountText", panel.transform, boldFont, 36f, HeaderCountColor,
                new Vector2(912f, -57.6f), new Vector2(220f, 60f), "0 / 14");

            // 슬롯 컨테이너
            GameObject slotsRoot = new GameObject("AchievementSlots", typeof(RectTransform));
            slotsRoot.layer = 5;
            RectTransform slotsRect = slotsRoot.GetComponent<RectTransform>();
            slotsRect.SetParent(panel.transform, false);
            slotsRect.anchorMin = Vector2.zero;
            slotsRect.anchorMax = Vector2.one;
            slotsRect.offsetMin = Vector2.zero;
            slotsRect.offsetMax = Vector2.zero;
            slotsRect.localScale = Vector3.one;

            // 14개 슬롯 배치: X=(10+(i%7)*35)*6, Y=(19+(i/7)*47)*6, 크기 210x270
            for (int i = 0; i < MilestoneUIController.ItemsPerPage; i++)
            {
                GameObject slotInstance = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab.gameObject, slotsRoot.transform);
                slotInstance.name = $"AchievementSlot_{i + 1}";
                RectTransform slotRect = slotInstance.GetComponent<RectTransform>();
                slotRect.anchorMin = slotRect.anchorMax = slotRect.pivot = new Vector2(0f, 1f);
                float slotX = (10 + (i % 7) * 35) * 6f;
                float slotY = (19 + (i / 7) * 47) * 6f;
                slotRect.anchoredPosition = new Vector2(slotX, -slotY);
                slotRect.sizeDelta = SlotSize;
                slotRect.localScale = Vector3.one;
                slotRect.localRotation = Quaternion.identity;
            }

            // 하단 설명칸 (MilestoneDetailView)
            MilestoneDetailView detailView = BuildDetailViewInPanel(
                panel.transform, sprites, silhouetteMaterial, boldFont, regularFont);

            // GameSceneUIRefs 직렬화 참조 연결
            uiRefs.ProgressionTitleText = titleText;
            uiRefs.ProgressionCountText = countText;
            uiRefs.ProgressionSlotParent = slotsRoot.transform;
            uiRefs.MilestoneDetailView = detailView;
            uiRefs.ProgressionToastSprite = sprites[CabinetArtRoot + "Toast.png"];
            uiRefs.ProgressionToastDoneSprite = sprites[CabinetArtRoot + "Toast_Done.png"];
            uiRefs.ProgressionSlotSprite = sprites[CabinetArtRoot + "Toast_Slot.png"];
            uiRefs.ProgressionSlotDoneSprite = sprites[CabinetArtRoot + "Toast_Slot_Done.png"];
            uiRefs.ProgressionBarSprite = sprites[CabinetArtRoot + "Toast_Bar.png"];
            uiRefs.ProgressionBarFillSprite = sprites[CabinetArtRoot + "Toast_BarFill.png"];
            uiRefs.ProgressionSilhouetteMaterial = silhouetteMaterial;
            uiRefs.ProgressionBoldFont = boldFont;
            uiRefs.ProgressionRegularFont = regularFont;
            EditorUtility.SetDirty(uiRefs);

            // KeyGuideHUD 씬 인스턴스 동기화
            Canvas quickSlotCanvas = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                .FirstOrDefault(c => c.name == "QuickSlotCanvas");
            if (quickSlotCanvas != null && keyGuidePrefab != null)
            {
                GameObject[] existing = Enumerable.Range(0, quickSlotCanvas.transform.childCount)
                    .Select(idx => quickSlotCanvas.transform.GetChild(idx).gameObject)
                    .Where(go => go.name == "KeyGuideHUD" || PrefabUtility.GetCorrespondingObjectFromSource(go) == keyGuidePrefab)
                    .ToArray();

                GameObject instance = null;
                foreach (GameObject candidate in existing)
                {
                    if (instance == null && PrefabUtility.GetCorrespondingObjectFromSource(candidate) == keyGuidePrefab)
                        instance = candidate;
                    else
                        UnityEngine.Object.DestroyImmediate(candidate);
                }

                if (instance == null)
                {
                    instance = (GameObject)PrefabUtility.InstantiatePrefab(keyGuidePrefab, quickSlotCanvas.transform);
                    instance.name = "KeyGuideHUD";
                }

                RectTransform rect = instance.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 16f);
                rect.sizeDelta = new Vector2(228f, 54f);
                rect.localScale = Vector3.one;
                rect.localRotation = Quaternion.identity;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
            }

            // 저장 직전 GameScene.unity 원본 백업 (최초 1회 보존)
            string backupDir = Path.GetDirectoryName(SceneBackupPath);
            if (!string.IsNullOrEmpty(backupDir)) Directory.CreateDirectory(backupDir);
            if (!File.Exists(SceneBackupPath) && File.Exists(ScenePath))
            {
                File.Copy(ScenePath, SceneBackupPath, false);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            ok = saved;
            return saved
                ? $"isDirty=false 확인·백업({SceneBackupPath}) 후 GameScene 저장 완료"
                : "GameScene 저장 실패";
        }

        [MenuItem("Tools/Nytherion/Progression/업적 진열장 정렬 순서만 적용")]
        private static void ApplyProgressionSortingOnly()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[AchievementSetup] 플레이 모드 중이어서 씬을 수정하지 않음");
                return;
            }

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[AchievementSetup] GameScene이 열려 있지 않음");
                return;
            }

            if (scene.isDirty)
            {
                Debug.LogError("[AchievementSetup] GameScene에 저장되지 않은 변경(isDirty=true)이 있어 중단함");
                return;
            }

            GameSceneUIRefs uiRefs = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            if (uiRefs == null || uiRefs.ProgressionMainPanel == null)
            {
                Debug.LogError("[AchievementSetup] GameSceneUIRefs 또는 ProgressionMainPanel을 찾지 못함");
                return;
            }

            EnsureProgressionPanelCanvas(uiRefs.ProgressionMainPanel, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            if (!saved)
                Debug.LogError("[AchievementSetup] GameScene 저장 실패");
            else
                Debug.Log("[AchievementSetup] ProgressionPanel Canvas(overrideSorting=true, sortingOrder=400) 및 GraphicRaycaster 적용·저장 완료");
        }

        private static Canvas FindRelicCanvas(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                .FirstOrDefault(c => c.name == "RelicCanvas");
        }

        private static void EnsureProgressionPanelCanvas(GameObject panel, Scene scene)
        {
            if (panel == null) return;

            Canvas relicCanvas = FindRelicCanvas(scene);
            GraphicRaycaster relicRaycaster = relicCanvas != null ? relicCanvas.GetComponent<GraphicRaycaster>() : null;

            int sortingLayerId = relicCanvas != null ? relicCanvas.sortingLayerID : 0;
            AdditionalCanvasShaderChannels shaderChannels = relicCanvas != null
                ? relicCanvas.additionalShaderChannels
                : DefaultAdditionalShaderChannels;

            Canvas panelCanvas = panel.GetComponent<Canvas>();
            if (panelCanvas == null) panelCanvas = panel.AddComponent<Canvas>();
            var canvasSo = new SerializedObject(panelCanvas);
            canvasSo.FindProperty("m_RenderMode").intValue = relicCanvas != null ? (int)relicCanvas.renderMode : (int)RenderMode.ScreenSpaceOverlay;
            canvasSo.FindProperty("m_OverrideSorting").boolValue = true;
            canvasSo.FindProperty("m_SortingOrder").intValue = ProgressionSortingOrder;
            canvasSo.FindProperty("m_SortingLayerID").intValue = sortingLayerId;
            canvasSo.FindProperty("m_AdditionalShaderChannelsFlag").intValue = (int)shaderChannels;
            SerializedProperty gammaProp = canvasSo.FindProperty("m_VertexColorAlwaysGammaSpace");
            if (gammaProp != null) gammaProp.boolValue = false;
            canvasSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(panelCanvas);

            GraphicRaycaster raycaster = panel.GetComponent<GraphicRaycaster>();
            if (raycaster == null) raycaster = panel.AddComponent<GraphicRaycaster>();
            raycaster.ignoreReversedGraphics = relicRaycaster == null || relicRaycaster.ignoreReversedGraphics;
            raycaster.blockingObjects = relicRaycaster != null ? relicRaycaster.blockingObjects : GraphicRaycaster.BlockingObjects.None;
            raycaster.blockingMask = relicRaycaster != null ? relicRaycaster.blockingMask : (LayerMask)(-1);
            EditorUtility.SetDirty(raycaster);
        }

        private static MilestoneDetailView BuildDetailViewInPanel(
            Transform panelTransform,
            Dictionary<string, Sprite> sprites,
            Material silhouetteMaterial,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            var root = new GameObject("DetailPanel", typeof(RectTransform), typeof(MilestoneDetailView));
            root.layer = 5;
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.SetParent(panelTransform, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.localScale = Vector3.one;

            // Cabinet_DetailIcon (84, 702) 132x132
            Image iconFrame = CreateTopLeftImage(
                "DetailIconFrame", root.transform, new Vector2(84f, -702f), new Vector2(132f, 132f),
                sprites[CabinetArtRoot + "Cabinet_DetailIcon.png"], false);

            // 유물 그림 (102, 720) 96x96 -> 프레임 내 (18, -18)
            Image iconImage = CreateTopLeftImage(
                "DetailRelicIcon", iconFrame.transform, new Vector2(18f, -18f), IconSize, null, false);
            iconImage.preserveAspect = true;
            iconImage.material = silhouetteMaterial;
            iconImage.color = DetailSilhouetteColor;

            // 이름: 왼쪽 x=252, 세로 가운데 720, Bold36 #f0e4d0
            TextMeshProUGUI nameText = CreateMidlineText(
                "DetailNameText", root.transform, boldFont, 36f, DetailNameColor,
                new Vector2(252f, -720f), new Vector2(744f, 48f), new Vector2(0f, 0.5f), TextAlignmentOptions.MidlineLeft);

            // 설명: 왼쪽 x=252, 첫 줄 세로 가운데 774, 줄 간격 36, 폭 744, 최대 2줄, Regular24 #c0a88c
            // TopLeft 박스에서 Galmuri11 24px의 '가' 세로 가운데는 박스 위쪽에서 약 15px 아래 -> y = -(774 - 15) = -759
            TextMeshProUGUI descText = CreateTopLeftText(
                "DetailDescriptionText", root.transform, regularFont, 24f, DetailDescColor,
                new Vector2(252f, -759f), new Vector2(744f, 80f), TextAlignmentOptions.TopLeft);
            descText.enableWordWrapping = true;
            descText.overflowMode = TextOverflowModes.Overflow;
            float defaultLineHeight = regularFont != null && regularFont.faceInfo.pointSize > 0
                ? regularFont.faceInfo.lineHeight * (24f / regularFont.faceInfo.pointSize)
                : 32f;
            descText.lineSpacing = (36f - defaultLineHeight) * (100f / 24f);

            // Cabinet_DetailBar (1044, 708) 312x30
            Image barBg = CreateTopLeftImage(
                "DetailProgressBar", root.transform, new Vector2(1044f, -708f), new Vector2(312f, 30f),
                sprites[CabinetArtRoot + "Cabinet_DetailBar.png"], false);

            // Cabinet_DetailBarFill (1050, 714) 300x18 -> 바 내 (6, -6)
            Image barFill = CreateTopLeftImage(
                "DetailProgressBarFill", barBg.transform, new Vector2(6f, -6f), new Vector2(300f, 18f),
                sprites[CabinetArtRoot + "Cabinet_DetailBarFill.png"], false);
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            barFill.fillAmount = 0f;

            // 진행 글자: 오른쪽 끝 1506, 세로 가운데 723, Bold24 #f0e4d0
            TextMeshProUGUI progressText = CreateMidlineText(
                "DetailProgressText", root.transform, boldFont, 24f, DetailProgressColor,
                new Vector2(1506f, -723f), new Vector2(150f, 36f), new Vector2(1f, 0.5f), TextAlignmentOptions.MidlineRight);

            // "보상"/"Reward": 왼쪽 1044, 세로 가운데 792, Regular24 #c0a88c
            TextMeshProUGUI rewardHeader = CreateMidlineText(
                "DetailRewardHeaderText", root.transform, regularFont, 24f, DetailRewardHdrColor,
                new Vector2(1044f, -792f), new Vector2(140f, 36f), new Vector2(0f, 0.5f), TextAlignmentOptions.MidlineLeft);
            rewardHeader.text = "보상";

            // 보상 이름: 헤더 오른쪽 24px 뒤, 세로 가운데 792, 오른쪽 끝 1506 이내, Bold24 #e8b468
            TextMeshProUGUI rewardValue = CreateMidlineText(
                "DetailRewardValueText", root.transform, boldFont, 24f, DetailRewardValColor,
                new Vector2(1116f, -792f), new Vector2(390f, 36f), new Vector2(0f, 0.5f), TextAlignmentOptions.MidlineLeft);
            rewardValue.overflowMode = TextOverflowModes.Ellipsis;

            MilestoneDetailView view = root.GetComponent<MilestoneDetailView>();
            var so = new SerializedObject(view);
            so.FindProperty("iconImage").objectReferenceValue = iconImage;
            so.FindProperty("nameText").objectReferenceValue = nameText;
            so.FindProperty("descriptionText").objectReferenceValue = descText;
            so.FindProperty("progressBarFillImage").objectReferenceValue = barFill;
            so.FindProperty("progressText").objectReferenceValue = progressText;
            so.FindProperty("rewardHeaderText").objectReferenceValue = rewardHeader;
            so.FindProperty("rewardValueText").objectReferenceValue = rewardValue;
            so.FindProperty("silhouetteMaterial").objectReferenceValue = silhouetteMaterial;
            so.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private static MilestoneSlotUI BuildMilestoneSlotPrefab(
            Dictionary<string, Sprite> sprites,
            Material silhouetteMaterial,
            TMP_FontAsset boldFont)
        {
            string dir = Path.GetDirectoryName(MilestoneSlotPrefabPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var root = new GameObject("MilestoneSlot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(MilestoneSlotUI));
            root.layer = 5;
            try
            {
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0f, 1f);
                rootRect.sizeDelta = SlotSize;

                // 칸 전체(240x336) 포인터 호버 감지용 투명 레이캐스트 영역
                Image hitArea = root.GetComponent<Image>();
                hitArea.sprite = null;
                hitArea.color = new Color(1f, 1f, 1f, 0f);
                hitArea.raycastTarget = true;

                // 1. Cabinet_Light (6, 6) 234x258
                Image lightImg = CreateTopLeftImage(
                    "CabinetLight", root.transform, LightPos, LightSize,
                    sprites[CabinetArtRoot + "Cabinet_Light.png"], false);
                lightImg.gameObject.SetActive(false);

                // 2. Cabinet_Stand (48, 210) 144x54
                Image standImg = CreateTopLeftImage(
                    "CabinetStand", root.transform, StandPos, StandSize,
                    sprites[CabinetArtRoot + "Cabinet_Stand.png"], false);

                // 3. Cabinet_StandBar (66, 234) 108x24 + Fill (72, 240) 96x12
                Image standBarBg = CreateTopLeftImage(
                    "StandProgressBar", root.transform, StandBarPos, StandBarSize,
                    sprites[CabinetArtRoot + "Cabinet_StandBar.png"], false);
                Image standBarFill = CreateTopLeftImage(
                    "StandProgressBarFill", standBarBg.transform, StandBarFillPos, StandBarFillSize,
                    sprites[CabinetArtRoot + "Cabinet_StandBarFill.png"], false);
                standBarFill.type = Image.Type.Filled;
                standBarFill.fillMethod = Image.FillMethod.Horizontal;
                standBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                standBarFill.fillAmount = 0f;
                standBarBg.gameObject.SetActive(false);

                // 4a. 선택 외곽선 12장 (받침대보다 앞, 유물보다 뒤, UI_Silhouette 흰색, raycastTarget=false)
                var outlineRootGo = new GameObject("OutlineGroup", typeof(RectTransform));
                outlineRootGo.layer = 5;
                RectTransform outlineRoot = outlineRootGo.GetComponent<RectTransform>();
                outlineRoot.SetParent(root.transform, false);
                outlineRoot.anchorMin = outlineRoot.anchorMax = outlineRoot.pivot = new Vector2(0f, 1f);
                outlineRoot.anchoredPosition = new Vector2(MilestoneSlotUI.IconBaseX, MilestoneSlotUI.IconBaseTopY);
                outlineRoot.sizeDelta = IconSize;

                var outlineImages = new Image[OutlineOffsets.Length];
                for (int k = 0; k < OutlineOffsets.Length; k++)
                {
                    Image outlineImg = CreateTopLeftImage(
                        $"Outline_{k}", outlineRoot, OutlineOffsets[k], IconSize, null, false);
                    outlineImg.preserveAspect = true;
                    outlineImg.material = silhouetteMaterial;
                    outlineImg.color = Color.white;
                    outlineImages[k] = outlineImg;
                }
                outlineRootGo.SetActive(false);

                // 4b. 유물 그림 96x96 (x=72, y=-(120+pad))
                Image iconImg = CreateTopLeftImage(
                    "RelicIcon", root.transform,
                    new Vector2(MilestoneSlotUI.IconBaseX, MilestoneSlotUI.IconBaseTopY), IconSize, null, false);
                iconImg.preserveAspect = true;
                iconImg.material = silhouetteMaterial;
                iconImg.color = SlotSilhouetteColor;

                // 5. Cabinet_Plate (0, 210) 210x60 + 이름 가운데 (105, 241.8) Bold24
                Image plateImg = CreateTopLeftImage(
                    "NamePlate", root.transform, PlatePos, PlateSize,
                    sprites[CabinetArtRoot + "Cabinet_Plate.png"], false);
                TextMeshProUGUI titleText = CreateCenteredTopLeftText(
                    "TitleText", plateImg.transform, boldFont, 24f, SlotTitleInProgColor,
                    new Vector2(105f, -31.8f), new Vector2(210f, 44f), "");

                MilestoneSlotUI slot = root.GetComponent<MilestoneSlotUI>();
                var so = new SerializedObject(slot);
                so.FindProperty("lightImage").objectReferenceValue = lightImg;
                so.FindProperty("standImage").objectReferenceValue = standImg;
                so.FindProperty("standBarRoot").objectReferenceValue = standBarBg.gameObject;
                so.FindProperty("standBarFillImage").objectReferenceValue = standBarFill;
                so.FindProperty("outlineRoot").objectReferenceValue = outlineRoot;
                SerializedProperty outlineArrayProp = so.FindProperty("outlineImages");
                outlineArrayProp.arraySize = outlineImages.Length;
                for (int k = 0; k < outlineImages.Length; k++)
                {
                    outlineArrayProp.GetArrayElementAtIndex(k).objectReferenceValue = outlineImages[k];
                }
                so.FindProperty("iconImage").objectReferenceValue = iconImg;
                so.FindProperty("plateImage").objectReferenceValue = plateImg;
                so.FindProperty("titleText").objectReferenceValue = titleText;
                so.FindProperty("standInProgressSprite").objectReferenceValue = sprites[CabinetArtRoot + "Cabinet_Stand.png"];
                so.FindProperty("standDoneSprite").objectReferenceValue = sprites[CabinetArtRoot + "Cabinet_Stand_Done.png"];
                so.FindProperty("plateInProgressSprite").objectReferenceValue = sprites[CabinetArtRoot + "Cabinet_Plate.png"];
                so.FindProperty("plateDoneSprite").objectReferenceValue = sprites[CabinetArtRoot + "Cabinet_Plate_Done.png"];
                so.FindProperty("silhouetteMaterial").objectReferenceValue = silhouetteMaterial;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, MilestoneSlotPrefabPath);
                return saved.GetComponent<MilestoneSlotUI>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void UpdateMilestoneControllerPrefab(MilestoneSlotUI slotPrefab, MilestoneDatabaseSO database)
        {
            GameObject controllerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneControllerPrefabPath);
            if (controllerPrefab == null) return;

            MilestoneUIController controller = controllerPrefab.GetComponent<MilestoneUIController>();
            if (controller == null) return;

            var so = new SerializedObject(controller);
            so.FindProperty("slotPrefab").objectReferenceValue = slotPrefab;
            so.FindProperty("milestoneDatabase").objectReferenceValue = database;
            so.FindProperty("unifiedTitle").stringValue = "Awards";
            so.FindProperty("milestonesToDisplay").ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controllerPrefab);
        }

        private static GameObject BuildKeyGuidePrefab(Sprite relicSprite, Sprite progressionSprite)
        {
            var entries = new (string name, Sprite sprite, float x)[]
            {
                ("Inventory", AssetDatabase.LoadAssetAtPath<Sprite>(KeyGuideArtRoot + "KeyGuide_Inventory.png"), KeyGuideHUDSetup.EntryPositionsX[0]),
                ("Relic", relicSprite, KeyGuideHUDSetup.EntryPositionsX[1]),
                ("Skill", AssetDatabase.LoadAssetAtPath<Sprite>(KeyGuideArtRoot + "KeyGuide_Skill.png"), KeyGuideHUDSetup.EntryPositionsX[2]),
                ("Progression", progressionSprite, KeyGuideHUDSetup.EntryPositionsX[3]),
            };

            var root = new GameObject("KeyGuideHUD", typeof(RectTransform));
            root.layer = 5;
            try
            {
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = KeyGuideHUDSetup.RootAnchor;
                rootRect.anchoredPosition = KeyGuideHUDSetup.RootPosition;
                rootRect.sizeDelta = KeyGuideHUDSetup.RootSize;

                for (int i = 0; i < entries.Length; i++)
                {
                    var child = new GameObject(entries[i].name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    child.layer = 5;
                    RectTransform rect = child.GetComponent<RectTransform>();
                    rect.SetParent(root.transform, false);
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = KeyGuideHUDSetup.IconSize;
                    rect.anchoredPosition = new Vector2(entries[i].x, 0f);

                    Image image = child.GetComponent<Image>();
                    image.sprite = entries[i].sprite;
                    image.color = Color.white;
                    image.type = Image.Type.Simple;
                    image.preserveAspect = false;
                    image.raycastTarget = false;
                }

                return PrefabUtility.SaveAsPrefabAsset(root, KeyGuidePrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Material EnsureSilhouetteMaterial()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(SilhouetteShaderPath) ?? Shader.Find("UI/Silhouette");
            if (shader == null) throw new InvalidOperationException("UI/Silhouette 셰이더를 찾지 못했습니다.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, SilhouetteMaterialPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpdateLocalizationTables()
        {
            SetLocalizationEntry(LocalizationTables.UI, "ui.progression.milestone", "업적", "Awards");
            SetLocalizationEntry(LocalizationTables.UI, "ui.progression.completed_count", "{0} / {1}", "{0} / {1}");
            SetLocalizationEntry(LocalizationTables.UI, "ui.progression.relic_unlocked", "{0} 해금", "{0}");
            SetLocalizationEntry(LocalizationTables.UI, "ui.milestone_tooltip.chip.done", "달성", "Done");
            SetLocalizationEntry(LocalizationTables.UI, "ui.milestone_tooltip.reward.header", "보상", "Reward");

            foreach (AchievementSpec spec in Specs)
            {
                SetLocalizationEntry(LocalizationTables.Progression, LocalizationKeys.MilestoneTitle(spec.Id), spec.TitleKr, spec.TitleEn);
                SetLocalizationEntry(LocalizationTables.Progression, LocalizationKeys.MilestoneCondition(spec.Id), spec.ConditionKr, spec.ConditionEn);
                SetLocalizationEntry(LocalizationTables.Progression, LocalizationKeys.MilestoneDescription(spec.Id), spec.DescriptionKr, spec.DescriptionEn);
            }
        }

        private static void SetLocalizationEntry(string tableName, string key, string korean, string english)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
            if (collection == null) return;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                string value = code != null && code.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? english : korean;
                StringTableEntry entry = table.GetEntry(key) ?? table.AddEntry(key, value);
                entry.Value = value;
                EditorUtility.SetDirty(table);
            }

            if (collection.SharedData != null)
            {
                EditorUtility.SetDirty(collection.SharedData);
            }
        }

        private static Sprite ConfigureAndLoadSprite(string path, out string summary, out bool ok)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                summary = "TextureImporter를 찾지 못함";
                ok = false;
                return null;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;

            string fileName = Path.GetFileName(path);
            bool isToast = string.Equals(fileName, "Toast.png", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(fileName, "Toast_Done.png", StringComparison.OrdinalIgnoreCase);
            Vector4 expectedBorder = isToast ? new Vector4(17f, 0f, 17f, 0f) : Vector4.zero;
            importer.spriteBorder = expectedBorder;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var verified = AssetImporter.GetAtPath(path) as TextureImporter;
            var verifiedSettings = new TextureImporterSettings();
            verified.ReadTextureSettings(verifiedSettings);

            bool borderOk = verified.spriteBorder == expectedBorder;
            ok = verified.textureType == TextureImporterType.Sprite
                && verified.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(verified.spritePixelsPerUnit, 100f)
                && verified.filterMode == FilterMode.Point
                && verified.textureCompression == TextureImporterCompression.Uncompressed
                && !verified.mipmapEnabled
                && verifiedSettings.spriteMeshType == SpriteMeshType.FullRect
                && borderOk;

            summary = $"type={verified.textureType}, mode={verified.spriteImportMode}, ppu={verified.spritePixelsPerUnit}, filter={verified.filterMode}, comp={verified.textureCompression}, mip={verified.mipmapEnabled}, mesh={verifiedSettings.spriteMeshType}" +
                      (isToast ? $", border={verified.spriteBorder}" : "");
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Image CreateTopLeftImage(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.raycastTarget = raycast;
            return image;
        }

        private static TextMeshProUGUI CreateTopLeftText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 rectSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = rectSize;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static TextMeshProUGUI CreateMidlineText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float size,
            Color color,
            Vector2 anchoredPos,
            Vector2 rectSize,
            Vector2 pivot,
            TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = rectSize;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static TextMeshProUGUI CreateCenteredTopLeftText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 centerPos, Vector2 rectSize, string initialText)
        {
            TextMeshProUGUI text = CreateMidlineText(
                name, parent, font, size, color, centerPos, rectSize, new Vector2(0.5f, 0.5f), TextAlignmentOptions.Center);
            text.text = initialText;
            return text;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, child);
        }

    }
}
