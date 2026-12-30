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
    /// <summary>업적 14종 에셋 생성·데이터베이스 교체·책 UI/토스트/키 안내 HUD 구성 및 검증을 수행한다.</summary>
    [InitializeOnLoad]
    public static class AchievementSetup
    {
        public const string Output = "output/achievements";
        public const string SetupMenuPath = "Tools/Nytherion/Progression/업적 14종 및 책 UI 적용";
        public const string VerifyMenuPath = "Tools/Nytherion/Progression/업적 14종 및 책 UI 검증";

        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string DataRoot = "Assets/Nytherion/Data/ScriptableObjects/";
        private const string AchievementsFolder = DataRoot + "Progression/Achievements";
        private const string MilestoneDatabasePath = DataRoot + "Progression/MilestoneDatabase.asset";
        private const string RelicsRoot = DataRoot + "Relics/";
        private const string BookArtRoot = "Assets/Nytherion/Art/UI/Progression/Book/";
        private const string InventoryArtRoot = "Assets/Nytherion/Art/UI/Inventory/";
        private const string KeyGuideArtRoot = "Assets/Nytherion/Art/UI/HUD/KeyGuide/";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string SilhouetteShaderPath = "Assets/Shaders/UI_Silhouette.shader";
        private const string SilhouetteMaterialPath = "Assets/Shaders/UI_Silhouette.mat";
        private const string MilestoneSlotPrefabPath = "Assets/Prefabs/UI/Progression/MilestoneSlot.prefab";
        private const string MilestoneTooltipPrefabPath = "Assets/Prefabs/UI/Progression/MilestoneTooltip.prefab";
        private const string MilestoneControllerPrefabPath = "Assets/Prefabs/Infrastructure/Managers/MilestoneUIController.prefab";
        private const string KeyGuidePrefabPath = "Assets/Prefabs/UI/HUD/KeyGuideHUD.prefab";
        private const string PlayPendingKey = "Nytherion.Achievements.VerifyPlay";

        // 책 크기 6배 (225x150 -> 1350x900, list_preview.py 4배 좌표의 1.5배)
        private const float BookScale = 6f;
        private const float PreviewToUnityScale = BookScale / 4f; // 1.5f
        private const float BookFontSize = 36f;
        private static readonly Vector2 BookSize = new Vector2(225f * BookScale, 150f * BookScale); // 1350x900
        private static readonly Vector2 RowSize = new Vector2(88f * BookScale, 23f * BookScale);    // 528x138
        private static readonly Vector2 SlotSize = new Vector2(20f * BookScale, 20f * BookScale);   // 120x120
        private static readonly Vector2 IconSize = new Vector2(16f * BookScale, 16f * BookScale);   // 96x96
        private static readonly Vector2 BarSize = new Vector2(62f * BookScale, 5f * BookScale);     // 372x30
        private static readonly Vector2 BarFillSize = new Vector2(60f * BookScale, 3f * BookScale); // 360x18
        private static readonly Vector2 PageArrowSize = new Vector2(18f * BookScale, 24f * BookScale); // 108x144
        private static readonly Vector2 PageLabelSize = new Vector2(38f * BookScale, 14f * BookScale); // 228x84
        private static readonly Vector2 PrevArrowPosition = new Vector2(-135f, -378f);
        private static readonly Vector2 NextArrowPosition = new Vector2(1377f, -378f);
        private static readonly Vector2 PageLabelPosition = new Vector2(561f, -834f);

        private static readonly Color32 TitleColor = new Color32(255, 255, 255, 255);      // #ffffff
        private static readonly Color32 ConditionColor = new Color32(220, 238, 240, 255);  // #dceef0
        private static readonly Color32 SilhouetteColor = new Color32(63, 120, 144, 255);  // #3f7890

        private static double playReadyAt;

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

        private static readonly string[] BookSpriteFiles =
        {
            BookArtRoot + "Progression_Book.png",
            BookArtRoot + "Progression_Row.png",
            BookArtRoot + "Progression_Row_Done.png",
            BookArtRoot + "Progression_Slot.png",
            BookArtRoot + "Progression_Slot_Done.png",
            BookArtRoot + "Progression_Bar.png",
            BookArtRoot + "Progression_BarFill.png",
            BookArtRoot + "Progression_Toast.png",
            BookArtRoot + "Progression_Toast_Done.png",
            BookArtRoot + "Progression_PagePrev.png",
            BookArtRoot + "Progression_PagePrev_Hover.png",
            BookArtRoot + "Progression_PageNext.png",
            BookArtRoot + "Progression_PageNext_Hover.png",
            BookArtRoot + "Progression_PageLabel.png",
            BookArtRoot + "Progression_Tooltip.png",
            BookArtRoot + "Progression_Tooltip_Chip.png",
            BookArtRoot + "Progression_Tooltip_Chip_Done.png",
            KeyGuideArtRoot + "KeyGuide_Progression.png",
        };

        static AchievementSetup()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PlayPendingKey, false))
                {
                    playReadyAt = EditorApplication.timeSinceStartup + 6d;
                }
            };
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            if (File.Exists(Output + "/refresh.request"))
            {
                File.Delete(Output + "/refresh.request");
                AssetDatabase.Refresh();
                return;
            }

            if (SessionState.GetBool(PlayPendingKey, false) && EditorApplication.isPlaying &&
                playReadyAt > 0d && EditorApplication.timeSinceStartup >= playReadyAt)
            {
                RunPlayModeVerification();
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(Output + "/setup.request"))
            {
                File.Delete(Output + "/setup.request");
                try { Apply(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/setup.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(Output + "/cleanup-scene.request"))
            {
                File.Delete(Output + "/cleanup-scene.request");
                try { CleanupLeftoverToastAndInspectScene(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/cleanup-scene.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(Output + "/import-toast.request"))
            {
                File.Delete(Output + "/import-toast.request");
                try
                {
                    ConfigureAndLoadSprite(BookArtRoot + "Progression_Toast.png", out _, out _);
                    ConfigureAndLoadSprite(BookArtRoot + "Progression_Toast_Done.png", out _, out _);
                    UpdateLocalizationTables();
                    AssetDatabase.SaveAssets();
                }
                catch (Exception ex) { Debug.LogException(ex); }
                return;
            }

            if (File.Exists(Output + "/verify.request"))
            {
                File.Delete(Output + "/verify.request");
                try { Verify(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/verification.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(Output + "/update-loc.request"))
            {
                File.Delete(Output + "/update-loc.request");
                try
                {
                    UpdateLocalizationTables();
                    AssetDatabase.SaveAssets();
                }
                catch (Exception ex) { Debug.LogException(ex); }
                return;
            }

            if (File.Exists(Output + "/verify-play.request"))
            {
                File.Delete(Output + "/verify-play.request");
                Scene scene = SceneManager.GetSceneByPath(ScenePath);
                if (!scene.IsValid() || !scene.isLoaded || scene.isDirty)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/play-verification.txt",
                        "SKIP GameScene이 열려 있지 않거나 저장되지 않은 변경이 있어 플레이 모드 진입 검증을 생략함", Encoding.UTF8);
                    return;
                }
                SessionState.SetBool(PlayPendingKey, true);
                EditorApplication.isPlaying = true;
            }
        }

        private static void RunPlayModeVerification()
        {
            var lines = new List<string>();
            try
            {
                GameSceneLifetimeScope scope = UnityEngine.Object.FindObjectOfType<GameSceneLifetimeScope>();
                Require(scope != null && scope.Container != null, "GameSceneLifetimeScope 컨테이너 초기화", lines);
                var tracker = scope.Container.Resolve(typeof(AchievementTracker)) as AchievementTracker;
                var controller = scope.Container.Resolve(typeof(MilestoneUIController)) as MilestoneUIController;
                var notification = scope.Container.Resolve(typeof(MilestoneNotificationController)) as MilestoneNotificationController;
                var progression = scope.Container.Resolve(typeof(IProgressionManager)) as IProgressionManager;
                Require(tracker != null, "DI 해결: AchievementTracker", lines);
                Require(controller != null && controller.IsInitialized, "DI 해결 및 초기화: MilestoneUIController", lines);
                Require(notification != null, "DI 해결: MilestoneNotificationController", lines);
                Require(progression != null && progression.GetAllMilestones().Count == 14, "DI 해결: IProgressionManager (14종)", lines);
            }
            catch (Exception ex)
            {
                lines.Add("FAIL " + ex);
            }
            finally
            {
                Directory.CreateDirectory(Output);
                File.WriteAllLines(Output + "/play-verification.txt", lines, Encoding.UTF8);
                SessionState.SetBool(PlayPendingKey, false);
                EditorApplication.isPlaying = false;
            }
        }

        [MenuItem(SetupMenuPath)]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            var report = new StringBuilder();
            bool passed = true;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report.AppendLine("FAIL 플레이 모드 중이어서 씬과 에셋을 건드리지 않음");
                File.WriteAllText(Output + "/setup.txt", report.ToString(), Encoding.UTF8);
                return;
            }

            // 1. 스프라이트 임포트 설정
            var sprites = new Dictionary<string, Sprite>();
            report.AppendLine("[임포트 설정]");
            foreach (string path in BookSpriteFiles)
            {
                if (!File.Exists(path))
                    throw new FileNotFoundException("업적 UI PNG 파일이 없습니다.", path);

                Sprite sprite = ConfigureAndLoadSprite(path, out string summary, out bool ok);
                sprites[path] = sprite;
                if (!ok || sprite == null) passed = false;
                report.AppendLine($"  - {Path.GetFileName(path)}: {summary}");
            }

            // 2. 실루엣 재질 생성/갱신
            Material silhouetteMaterial = EnsureSilhouetteMaterial();
            if (silhouetteMaterial == null) passed = false;

            // 3. 업적 14종 에셋 생성/갱신 및 MilestoneDatabase 교체
            EnsureFolder(DataRoot + "Progression", "Achievements");
            var createdMilestones = new List<MilestoneData>(Specs.Length);
            report.AppendLine("[업적 14종 에셋]");
            foreach (AchievementSpec spec in Specs)
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicsRoot + spec.RelicRelativePath + ".asset");
                if (relic == null) throw new InvalidOperationException("유물 에셋을 찾지 못함: " + spec.RelicRelativePath);

                EnemyData targetEnemy = !string.IsNullOrEmpty(spec.TargetEnemyPath)
                    ? AssetDatabase.LoadAssetAtPath<EnemyData>(spec.TargetEnemyPath)
                    : null;
                if (!string.IsNullOrEmpty(spec.TargetEnemyPath) && targetEnemy == null)
                    throw new InvalidOperationException("대상 보스 EnemyData를 찾지 못함: " + spec.TargetEnemyPath);

                string assetPath = $"{AchievementsFolder}/{spec.Id}.asset";
                MilestoneData milestone = AssetDatabase.LoadAssetAtPath<MilestoneData>(assetPath);
                if (milestone == null)
                {
                    milestone = ScriptableObject.CreateInstance<MilestoneData>();
                    AssetDatabase.CreateAsset(milestone, assetPath);
                }

                milestone.milestoneID = spec.Id;
                milestone.title = spec.TitleKr;
                milestone.conditionText = spec.ConditionKr;
                milestone.description = spec.DescriptionKr;
                milestone.icon = relic.Image;
                milestone.progressionType = spec.Type;
                milestone.targetValue = spec.Target;
                milestone.targetEnemy = targetEnemy;
                milestone.requiredMilestones = Array.Empty<MilestoneData>();
                milestone.rewards = new List<RewardData>
                {
                    new RewardData
                    {
                        rewardType = RewardType.RelicUnlock,
                        relicData = relic,
                        amount = 1
                    }
                };
                EditorUtility.SetDirty(milestone);
                createdMilestones.Add(milestone);
                report.AppendLine($"  - {spec.Id} ({spec.TitleKr}) -> {relic.relicName}, target={spec.Target}, enemy={(targetEnemy != null ? targetEnemy.name : "-")}");
            }

            MilestoneDatabaseSO database = AssetDatabase.LoadAssetAtPath<MilestoneDatabaseSO>(MilestoneDatabasePath);
            if (database == null) throw new InvalidOperationException("MilestoneDatabase.asset을 찾지 못함");
            database.allMilestones = createdMilestones;
            EditorUtility.SetDirty(database);

            // 4. SlimeSpecimen의 unlockMilestoneID("Drone") 비우기
            RelicData slimeSpecimen = AssetDatabase.LoadAssetAtPath<RelicData>(RelicsRoot + "SkillRelics/SlimeSpecimen.asset");
            if (slimeSpecimen != null && !string.IsNullOrEmpty(slimeSpecimen.unlockMilestoneID))
            {
                slimeSpecimen.unlockMilestoneID = string.Empty;
                EditorUtility.SetDirty(slimeSpecimen);
            }

            // 5. 로컬라이제이션 StringTable 갱신
            UpdateLocalizationTables();

            // 6. MilestoneSlot.prefab 및 MilestoneUIController.prefab 갱신
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            if (boldFont == null || regularFont == null)
                throw new InvalidOperationException("Galmuri11 TMP 폰트 에셋을 찾지 못했습니다.");

            MilestoneSlotUI slotPrefab = BuildMilestoneSlotPrefab(sprites, silhouetteMaterial, boldFont, regularFont);
            MilestoneTooltip tooltipPrefab = BuildMilestoneTooltipPrefab(
                sprites[BookArtRoot + "Progression_Tooltip.png"],
                sprites[BookArtRoot + "Progression_Tooltip_Chip.png"],
                sprites[BookArtRoot + "Progression_Tooltip_Chip_Done.png"],
                silhouetteMaterial,
                boldFont,
                regularFont);
            UpdateMilestoneControllerPrefab(slotPrefab, database);

            // 7. KeyGuideHUD.prefab 갱신 (4개 아이콘)
            GameObject keyGuidePrefab = BuildKeyGuidePrefab(sprites[KeyGuideArtRoot + "KeyGuide_Progression.png"]);

            AssetDatabase.SaveAssets();

            // 8. 열려 있는 GameScene의 ProgressionPanel, GameSceneUIRefs, KeyGuideHUD 갱신
            string sceneStatus = UpdateGameScene(
                sprites,
                silhouetteMaterial,
                boldFont,
                regularFont,
                slotPrefab,
                tooltipPrefab,
                keyGuidePrefab,
                out bool sceneOk);
            if (!sceneOk) passed = false;

            report.Insert(0, (passed ? "PASS" : "FAIL") + Environment.NewLine);
            report.AppendLine($"[책 배율] 원본 225x150 x {BookScale} = {BookSize.x}x{BookSize.y}");
            report.AppendLine($"[씬 저장 상태] {sceneStatus}");

            File.WriteAllText(Output + "/setup.txt", report.ToString(), Encoding.UTF8);
        }

        private static string UpdateGameScene(
            Dictionary<string, Sprite> sprites,
            Material silhouetteMaterial,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            MilestoneSlotUI slotPrefab,
            MilestoneTooltip tooltipPrefab,
            GameObject keyGuidePrefab,
            out bool ok)
        {
            ok = true;
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                ok = false;
                return "GameScene이 열려 있지 않아 씬을 수정하지 않음";
            }

            bool wasDirty = scene.isDirty;

            GameSceneUIRefs uiRefs = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();

            if (uiRefs == null || uiRefs.ProgressionMainPanel == null)
            {
                ok = false;
                return "GameSceneUIRefs 또는 ProgressionMainPanel을 찾을 수 없음";
            }

            // ProgressionPanel 재구성
            GameObject panel = uiRefs.ProgressionMainPanel;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = BookSize;
            panelRect.localScale = Vector3.one;
            panelRect.localRotation = Quaternion.identity;

            Image panelImage = panel.GetComponent<Image>() ?? panel.AddComponent<Image>();
            panelImage.sprite = sprites[BookArtRoot + "Progression_Book.png"];
            panelImage.color = Color.white;
            panelImage.type = Image.Type.Simple;
            panelImage.preserveAspect = false;
            panelImage.raycastTarget = true;

            if (panel.GetComponent<CanvasGroup>() == null)
                panel.AddComponent<CanvasGroup>();

            // 기존 자식 정리 (중복 방지)
            for (int i = panel.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
            }

            // 왼쪽 헤더 "업적": list_preview.py (242, 76) * 1.5 = (363, -114)
            TextMeshProUGUI leftHeader = CreateCenteredTopLeftText(
                "LeftTitleText", panel.transform, boldFont, BookFontSize, TitleColor,
                new Vector2(242f * PreviewToUnityScale, -76f * PreviewToUnityScale),
                new Vector2(525f, 60f), "업적");

            // 오른쪽 헤더 "달성 0 / 14": list_preview.py (658, 76) * 1.5 = (987, -114)
            TextMeshProUGUI rightHeader = CreateCenteredTopLeftText(
                "RightCountText", panel.transform, boldFont, BookFontSize, TitleColor,
                new Vector2(658f * PreviewToUnityScale, -76f * PreviewToUnityScale),
                new Vector2(525f, 60f), "달성 0 / 14");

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

            // 8개 슬롯 배치 (왼쪽 4칸, 오른쪽 4칸)
            for (int i = 0; i < MilestoneUIController.ItemsPerPage; i++)
            {
                GameObject slotInstance = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab.gameObject, slotsRoot.transform);
                slotInstance.name = $"AchievementSlot_{i + 1}";
                RectTransform slotRect = slotInstance.GetComponent<RectTransform>();
                slotRect.anchorMin = slotRect.anchorMax = slotRect.pivot = new Vector2(0f, 1f);
                float previewX = (i < 4 ? 16f : 120f) * 4f + 2f;
                float previewY = (30f + (i % 4) * 24f) * 4f;
                slotRect.anchoredPosition = new Vector2(previewX * PreviewToUnityScale, -previewY * PreviewToUnityScale);
                slotRect.sizeDelta = RowSize;
                slotRect.localScale = Vector3.one;
                slotRect.localRotation = Quaternion.identity;
            }

            // 페이지 넘김 버튼 (SpriteSwap, Navigation None) 및 번호표
            Button prevButton = CreatePageArrowButton(
                "PreviousPageButton",
                panel.transform,
                sprites[BookArtRoot + "Progression_PagePrev.png"],
                sprites[BookArtRoot + "Progression_PagePrev_Hover.png"],
                PrevArrowPosition);
            Button nextButton = CreatePageArrowButton(
                "NextPageButton",
                panel.transform,
                sprites[BookArtRoot + "Progression_PageNext.png"],
                sprites[BookArtRoot + "Progression_PageNext_Hover.png"],
                NextArrowPosition);

            Image pageLabelBg = CreateTopLeftImage(
                "PageLabel",
                panel.transform,
                PageLabelPosition,
                PageLabelSize,
                sprites[BookArtRoot + "Progression_PageLabel.png"],
                false);
            var pageLabelTextGo = new GameObject("PageLabelText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            pageLabelTextGo.layer = 5;
            RectTransform pageLabelTextRect = pageLabelTextGo.GetComponent<RectTransform>();
            pageLabelTextRect.SetParent(pageLabelBg.transform, false);
            pageLabelTextRect.anchorMin = Vector2.zero;
            pageLabelTextRect.anchorMax = Vector2.one;
            pageLabelTextRect.offsetMin = Vector2.zero;
            pageLabelTextRect.offsetMax = Vector2.zero;
            TextMeshProUGUI pageLabelText = pageLabelTextGo.GetComponent<TextMeshProUGUI>();
            pageLabelText.font = boldFont;
            pageLabelText.fontSize = BookFontSize;
            pageLabelText.color = TitleColor;
            pageLabelText.alignment = TextAlignmentOptions.Center;
            pageLabelText.enableWordWrapping = false;
            pageLabelText.raycastTarget = false;
            pageLabelText.text = "1 / 2";

            // 업적 전용 툴팁 (책·화살표·번호표보다 앞에 그려지도록 마지막 자식으로 배치)
            GameObject tooltipInstanceGo = (GameObject)PrefabUtility.InstantiatePrefab(tooltipPrefab.gameObject, panel.transform);
            tooltipInstanceGo.name = "MilestoneTooltip";
            tooltipInstanceGo.transform.SetAsLastSibling();
            MilestoneTooltip tooltipInstance = tooltipInstanceGo.GetComponent<MilestoneTooltip>();

            // GameSceneUIRefs 직렬화 참조 연결
            uiRefs.ProgressionTitleText = leftHeader;
            uiRefs.ProgressionCountText = rightHeader;
            uiRefs.ProgressionSlotParent = slotsRoot.transform;
            uiRefs.ProgressionPreviousPageButton = prevButton;
            uiRefs.ProgressionNextPageButton = nextButton;
            uiRefs.ProgressionPageLabelRoot = pageLabelBg.gameObject;
            uiRefs.ProgressionPageLabelText = pageLabelText;
            uiRefs.MilestoneTooltip = tooltipInstance;
            uiRefs.ProgressionToastSprite = sprites[BookArtRoot + "Progression_Toast.png"];
            uiRefs.ProgressionToastDoneSprite = sprites[BookArtRoot + "Progression_Toast_Done.png"];
            uiRefs.ProgressionSlotSprite = sprites[BookArtRoot + "Progression_Slot.png"];
            uiRefs.ProgressionSlotDoneSprite = sprites[BookArtRoot + "Progression_Slot_Done.png"];
            uiRefs.ProgressionBarSprite = sprites[BookArtRoot + "Progression_Bar.png"];
            uiRefs.ProgressionBarFillSprite = sprites[BookArtRoot + "Progression_BarFill.png"];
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

            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty)
            {
                bool saved = EditorSceneManager.SaveScene(scene);
                ok = saved;
                return saved ? "변경 직전 isDirty=false -> GameScene 저장 완료" : "GameScene 저장 실패";
            }

            return "사용자 저장 필요 (변경 직전 isDirty=true이므로 저장하지 않음)";
        }

        private static MilestoneSlotUI BuildMilestoneSlotPrefab(
            Dictionary<string, Sprite> sprites,
            Material silhouetteMaterial,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            string dir = Path.GetDirectoryName(MilestoneSlotPrefabPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var root = new GameObject("MilestoneSlot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(MilestoneSlotUI));
            root.layer = 5;
            try
            {
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0f, 1f);
                rootRect.sizeDelta = RowSize;

                Image rowImage = root.GetComponent<Image>();
                rowImage.sprite = sprites[BookArtRoot + "Progression_Row.png"];
                rowImage.color = Color.white;
                rowImage.type = Image.Type.Simple;
                rowImage.raycastTarget = true;

                // Slot Frame: list_preview.py (x+8, y+6) * 2 = (16, -12), size 160x160
                Image slotFrame = CreateTopLeftImage("SlotFrame", root.transform,
                    new Vector2(8f * PreviewToUnityScale, -6f * PreviewToUnityScale), SlotSize,
                    sprites[BookArtRoot + "Progression_Slot.png"], false);

                // Relic Icon: list_preview.py (x+16, y+14) * 2 = (32, -28), size 128x128
                Image iconImage = CreateTopLeftImage("RelicIcon", root.transform,
                    new Vector2(16f * PreviewToUnityScale, -14f * PreviewToUnityScale), IconSize,
                    null, false);
                iconImage.preserveAspect = true;
                iconImage.material = silhouetteMaterial;
                iconImage.color = SilhouetteColor;

                // Title: list_preview.py (x+96, y+10 or y+18) * 1.5 = (144, -15 or -27)
                TextMeshProUGUI titleText = CreateTopLeftText("TitleText", root.transform, boldFont, BookFontSize, TitleColor,
                    new Vector2(96f * PreviewToUnityScale, -10f * PreviewToUnityScale),
                    new Vector2(250f * PreviewToUnityScale, 30f * PreviewToUnityScale), TextAlignmentOptions.TopLeft);

                // Condition: list_preview.py (x+96, y+38 or y+50) * 1.5 = (144, -57 or -75), mw=250*1.5=375
                TextMeshProUGUI conditionText = CreateTopLeftText("ConditionText", root.transform, regularFont, BookFontSize, ConditionColor,
                    new Vector2(96f * PreviewToUnityScale, -38f * PreviewToUnityScale),
                    new Vector2(250f * PreviewToUnityScale, 28f * PreviewToUnityScale), TextAlignmentOptions.TopLeft);

                // Progress Bar: list_preview.py (x+94, y+68) * 2 = (188, -136), size 496x40
                Image barBg = CreateTopLeftImage("ProgressBar", root.transform,
                    new Vector2(94f * PreviewToUnityScale, -68f * PreviewToUnityScale), BarSize,
                    sprites[BookArtRoot + "Progression_Bar.png"], false);

                // Progress Bar Fill: offset (4, 4) * 2 = (8, -8), size 480x24
                Image barFill = CreateTopLeftImage("ProgressBarFill", barBg.transform,
                    new Vector2(4f * PreviewToUnityScale, -4f * PreviewToUnityScale), BarFillSize,
                    sprites[BookArtRoot + "Progression_BarFill.png"], false);
                barFill.type = Image.Type.Filled;
                barFill.fillMethod = Image.FillMethod.Horizontal;
                barFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                barFill.fillAmount = 0f;

                MilestoneSlotUI slot = root.GetComponent<MilestoneSlotUI>();
                var so = new SerializedObject(slot);
                so.FindProperty("rowBackgroundImage").objectReferenceValue = rowImage;
                so.FindProperty("slotFrameImage").objectReferenceValue = slotFrame;
                so.FindProperty("iconImage").objectReferenceValue = iconImage;
                so.FindProperty("titleText").objectReferenceValue = titleText;
                so.FindProperty("conditionText").objectReferenceValue = conditionText;
                so.FindProperty("progressBarRoot").objectReferenceValue = barBg.gameObject;
                so.FindProperty("progressBarFillImage").objectReferenceValue = barFill;
                so.FindProperty("rowInProgressSprite").objectReferenceValue = sprites[BookArtRoot + "Progression_Row.png"];
                so.FindProperty("rowDoneSprite").objectReferenceValue = sprites[BookArtRoot + "Progression_Row_Done.png"];
                so.FindProperty("slotInProgressSprite").objectReferenceValue = sprites[BookArtRoot + "Progression_Slot.png"];
                so.FindProperty("slotDoneSprite").objectReferenceValue = sprites[BookArtRoot + "Progression_Slot_Done.png"];
                so.FindProperty("silhouetteMaterial").objectReferenceValue = silhouetteMaterial;
                so.FindProperty("titleProgressY").floatValue = -10f * PreviewToUnityScale;
                so.FindProperty("titleDoneY").floatValue = -18f * PreviewToUnityScale;
                so.FindProperty("conditionProgressY").floatValue = -38f * PreviewToUnityScale;
                so.FindProperty("conditionDoneY").floatValue = -50f * PreviewToUnityScale;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, MilestoneSlotPrefabPath);
                return saved.GetComponent<MilestoneSlotUI>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static MilestoneTooltip BuildMilestoneTooltipPrefab(
            Sprite tooltipSprite,
            Sprite chipSprite,
            Sprite chipDoneSprite,
            Material silhouetteMaterial,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            string dir = Path.GetDirectoryName(MilestoneTooltipPrefabPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var root = new GameObject("MilestoneTooltip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(MilestoneTooltip));
            root.layer = 5;
            try
            {
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0f, 1f);
                rootRect.anchoredPosition = Vector2.zero;
                rootRect.sizeDelta = new Vector2(MilestoneTooltip.TooltipWidth, MilestoneTooltip.BaseTooltipHeight);

                Image bg = root.GetComponent<Image>();
                bg.sprite = tooltipSprite;
                bg.color = Color.white;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 0.25f;
                bg.preserveAspect = false;
                bg.raycastTarget = false;

                CanvasGroup cg = root.GetComponent<CanvasGroup>();
                cg.alpha = 0f;
                cg.interactable = false;
                cg.blocksRaycasts = false;

                Color32 darkColor = new Color32(23, 48, 63, 255); // #17303f

                // 이름: Galmuri11-Bold 36, #17303f, 왼쪽 정렬, (44, -46), 350x48, 한 줄
                TextMeshProUGUI nameText = CreateTopLeftText(
                    "NameText", root.transform, boldFont, 36f, darkColor,
                    new Vector2(44f, -46f), new Vector2(350f, 48f), TextAlignmentOptions.MidlineLeft);

                // 상태 칩: (408, -44) 152x48, 글자 Galmuri11 24 흰색, 칩 가운데
                Image chipImg = CreateTopLeftImage(
                    "StatusChip", root.transform, new Vector2(408f, -44f), new Vector2(152f, 48f), chipSprite, false);
                var statusGo = new GameObject("StatusText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                statusGo.layer = 5;
                RectTransform statusRect = statusGo.GetComponent<RectTransform>();
                statusRect.SetParent(chipImg.transform, false);
                statusRect.anchorMin = Vector2.zero;
                statusRect.anchorMax = Vector2.one;
                statusRect.offsetMin = Vector2.zero;
                statusRect.offsetMax = Vector2.zero;
                TextMeshProUGUI statusText = statusGo.GetComponent<TextMeshProUGUI>();
                statusText.font = regularFont;
                statusText.fontSize = 24f;
                statusText.color = Color.white;
                statusText.alignment = TextAlignmentOptions.Center;
                statusText.enableWordWrapping = false;
                statusText.overflowMode = TextOverflowModes.Ellipsis;
                statusText.raycastTarget = false;

                // 설명: Galmuri11 24, #17303f, (44, -130), 520x(36n), 줄 간격 36
                TextMeshProUGUI descText = CreateTopLeftText(
                    "DescriptionText", root.transform, regularFont, 24f, darkColor,
                    new Vector2(MilestoneTooltip.DescriptionX, MilestoneTooltip.DescriptionY),
                    new Vector2(MilestoneTooltip.DescriptionWidth, MilestoneTooltip.LineStep),
                    TextAlignmentOptions.TopLeft);
                descText.enableWordWrapping = true;
                float defaultLineHeight = regularFont != null && regularFont.faceInfo.pointSize > 0
                    ? regularFont.faceInfo.lineHeight * (24f / regularFont.faceInfo.pointSize)
                    : 24f;
                descText.lineSpacing = (MilestoneTooltip.LineStep - defaultLineHeight) * (100f / 24f);

                // 유물 그림: (48, -(192+k)), 96x96
                Image iconImg = CreateTopLeftImage(
                    "IconImage", root.transform,
                    new Vector2(MilestoneTooltip.IconX, MilestoneTooltip.IconBaseY),
                    new Vector2(96f, 96f), null, false);
                iconImg.preserveAspect = true;

                // 보상 머리말: Galmuri11 24, #9be8f2, (168, -(204+k))
                TextMeshProUGUI rewardHeaderText = CreateTopLeftText(
                    "RewardHeaderText", root.transform, regularFont, 24f, new Color32(155, 232, 242, 255),
                    new Vector2(MilestoneTooltip.RewardTextX, MilestoneTooltip.RewardHeaderBaseY),
                    new Vector2(380f, 32f), TextAlignmentOptions.TopLeft);
                rewardHeaderText.text = "보상";

                // 유물 이름: Galmuri11-Bold 24, (168, -(240+k)), 380x32
                TextMeshProUGUI rewardText = CreateTopLeftText(
                    "RewardText", root.transform, boldFont, 24f, new Color32(130, 184, 204, 255),
                    new Vector2(MilestoneTooltip.RewardTextX, MilestoneTooltip.RewardValueBaseY),
                    new Vector2(380f, 32f), TextAlignmentOptions.TopLeft);

                MilestoneTooltip tooltip = root.GetComponent<MilestoneTooltip>();
                var so = new SerializedObject(tooltip);
                so.FindProperty("canvasGroup").objectReferenceValue = cg;
                so.FindProperty("iconImage").objectReferenceValue = iconImg;
                so.FindProperty("nameText").objectReferenceValue = nameText;
                so.FindProperty("statusChipImage").objectReferenceValue = chipImg;
                so.FindProperty("statusChipSprite").objectReferenceValue = chipSprite;
                so.FindProperty("statusChipDoneSprite").objectReferenceValue = chipDoneSprite;
                so.FindProperty("statusText").objectReferenceValue = statusText;
                so.FindProperty("descriptionText").objectReferenceValue = descText;
                so.FindProperty("rewardHeaderText").objectReferenceValue = rewardHeaderText;
                so.FindProperty("rewardText").objectReferenceValue = rewardText;
                so.FindProperty("defaultSilhouetteMaterial").objectReferenceValue = silhouetteMaterial;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, MilestoneTooltipPrefabPath);
                return saved.GetComponent<MilestoneTooltip>();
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
            so.FindProperty("unifiedTitle").stringValue = "Achievements";
            so.FindProperty("milestonesToDisplay").ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controllerPrefab);
        }

        private static GameObject BuildKeyGuidePrefab(Sprite progressionSprite)
        {
            var entries = new (string name, Sprite sprite, float x)[]
            {
                ("Inventory", AssetDatabase.LoadAssetAtPath<Sprite>(KeyGuideArtRoot + "KeyGuide_Inventory.png"), -90f),
                ("Relic", AssetDatabase.LoadAssetAtPath<Sprite>(KeyGuideArtRoot + "KeyGuide_Relic.png"), -30f),
                ("Skill", AssetDatabase.LoadAssetAtPath<Sprite>(KeyGuideArtRoot + "KeyGuide_Skill.png"), 30f),
                ("Progression", progressionSprite, 90f),
            };

            var root = new GameObject("KeyGuideHUD", typeof(RectTransform));
            root.layer = 5;
            try
            {
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0.5f, 0f);
                rootRect.anchoredPosition = new Vector2(0f, 16f);
                rootRect.sizeDelta = new Vector2(228f, 54f);

                for (int i = 0; i < entries.Length; i++)
                {
                    var child = new GameObject(entries[i].name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    child.layer = 5;
                    RectTransform rect = child.GetComponent<RectTransform>();
                    rect.SetParent(root.transform, false);
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = new Vector2(48f, 54f);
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
            SetLocalizationEntry(LocalizationTables.UI, "ui.progression.milestone", "업적", "Achievements");
            SetLocalizationEntry(LocalizationTables.UI, "ui.progression.completed_count", "달성 {0} / {1}", "Completed {0} / {1}");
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

            bool isToast = path.EndsWith("Progression_Toast.png", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith("Progression_Toast_Done.png", StringComparison.OrdinalIgnoreCase);
            bool isTooltip = path.EndsWith("Progression_Tooltip.png", StringComparison.OrdinalIgnoreCase);
            if (isToast)
            {
                importer.spriteBorder = new Vector4(17f, 0f, 17f, 0f);
            }
            else if (isTooltip)
            {
                importer.spriteBorder = new Vector4(0f, 48f, 0f, 36f);
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var verified = AssetImporter.GetAtPath(path) as TextureImporter;
            var verifiedSettings = new TextureImporterSettings();
            verified.ReadTextureSettings(verifiedSettings);

            bool borderOk = (!isToast || verified.spriteBorder == new Vector4(17f, 0f, 17f, 0f)) &&
                            (!isTooltip || verified.spriteBorder == new Vector4(0f, 48f, 0f, 36f));
            ok = verified.textureType == TextureImporterType.Sprite
                && verified.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(verified.spritePixelsPerUnit, 100f)
                && verified.filterMode == FilterMode.Point
                && verified.textureCompression == TextureImporterCompression.Uncompressed
                && !verified.mipmapEnabled
                && verifiedSettings.spriteMeshType == SpriteMeshType.FullRect
                && borderOk;

            summary = $"type={verified.textureType}, mode={verified.spriteImportMode}, ppu={verified.spritePixelsPerUnit}, filter={verified.filterMode}, comp={verified.textureCompression}, mip={verified.mipmapEnabled}, mesh={verifiedSettings.spriteMeshType}" +
                      ((isToast || isTooltip) ? $", border={verified.spriteBorder}" : "");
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
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static TextMeshProUGUI CreateCenteredTopLeftText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 centerPos, Vector2 rectSize, string initialText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centerPos;
            rect.sizeDelta = rectSize;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.text = initialText;
            return text;
        }

        private static Button CreatePageArrowButton(string name, Transform parent, Sprite normalSprite, Sprite hoverSprite, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = PageArrowSize;

            Image image = go.GetComponent<Image>();
            image.sprite = normalSprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = true;

            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            var spriteState = button.spriteState;
            spriteState.highlightedSprite = hoverSprite;
            spriteState.pressedSprite = hoverSprite;
            spriteState.selectedSprite = normalSprite;
            spriteState.disabledSprite = normalSprite;
            button.spriteState = spriteState;

            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            return button;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, child);
        }

        [MenuItem(VerifyMenuPath)]
        public static void Verify()
        {
            Directory.CreateDirectory(Output);
            var results = new List<string>();
            bool allPassed = true;
            string tempSavePath = Path.Combine(Path.GetTempPath(), "nytherion_achv_verify_" + Guid.NewGuid().ToString("N") + ".json");

            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            int beforeRootCount = -1;
            int beforeTotalCount = -1;
            if (openScene.IsValid() && openScene.isLoaded)
            {
                CountSceneObjects(openScene, out beforeRootCount, out beforeTotalCount);
            }

            try
            {
                using (new EditorSceneCleanupScope())
                {
                    // 1. 데이터베이스 및 에셋 14종 검증
                    MilestoneDatabaseSO database = AssetDatabase.LoadAssetAtPath<MilestoneDatabaseSO>(MilestoneDatabasePath);
                    Require(database != null && database.allMilestones != null, "MilestoneDatabase 로드", results);
                    var milestones = database.allMilestones.Where(m => m != null).ToList();
                    Require(milestones.Count == 14, "업적 14개 등록 (" + milestones.Count + "개)", results);
                    Require(milestones.Select(m => m.milestoneID).Distinct().Count() == 14, "업적 ID 중복 없음", results);

                    for (int i = 0; i < Specs.Length; i++)
                    {
                        MilestoneData m = milestones[i];
                        RelicData expectedRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicsRoot + Specs[i].RelicRelativePath + ".asset");
                        Require(m.milestoneID == Specs[i].Id &&
                            m.rewards != null && m.rewards.Count == 1 &&
                            m.rewards[0].rewardType == RewardType.RelicUnlock &&
                            m.rewards[0].relicData == expectedRelic &&
                            expectedRelic.Image != null &&
                            m.DisplayIcon == expectedRelic.Image,
                            $"업적 순서·보상 유물·아이콘 확인: {Specs[i].Id} -> {expectedRelic?.relicName}", results);
                    }

                    RelicData slimeSpecimen = AssetDatabase.LoadAssetAtPath<RelicData>(RelicsRoot + "SkillRelics/SlimeSpecimen.asset");
                    Require(slimeSpecimen != null && string.IsNullOrEmpty(slimeSpecimen.unlockMilestoneID),
                        "SlimeSpecimen unlockMilestoneID 비움", results);

                    // 2. 임시 PreviewScene에서 가챠 해금 + 14종 판정(성공/실패) + 저장/재로드 + 재구독 검증
                    Scene preview = EditorSceneManager.NewPreviewScene();
                    try
                    {
                        VerifyRuntimeLogic(preview, database, milestones, tempSavePath, results);
                    }
                    finally
                    {
                        EditorSceneManager.ClosePreviewScene(preview);
                    }

                    // 3. UI 참조·페이지·텍스트 넘침·KeyGuideHUD 검증
                    VerifyUIAndKeyGuide(milestones, results);

                    // 4. 토스트 4배(동적 너비 480~720, 폰트 24) 한국어·영어 테두리 여백 및 진행 알림 겹침 계측
                    WriteToastVerificationReport(milestones, results);
                }

                // 5. 검증 실행 전후 열린 GameScene 오브젝트 수 일치 및 MilestoneNotificationHUD 0개 확인
                if (openScene.IsValid() && openScene.isLoaded)
                {
                    CountSceneObjects(openScene, out int afterRootCount, out int afterTotalCount);
                    int toastHudCount = openScene.GetRootGameObjects().Count(go => go != null && go.name == "MilestoneNotificationHUD");
                    Require(afterRootCount == beforeRootCount && afterTotalCount == beforeTotalCount,
                        $"검증 전후 열린 씬 오브젝트 수 일치 (루트 {beforeRootCount}->{afterRootCount}, 전체 {beforeTotalCount}->{afterTotalCount})", results);
                    Require(toastHudCount == 0,
                        $"검증 후 열린 씬 MilestoneNotificationHUD 잔여물 0개 (현재 {toastHudCount}개)", results);
                }
            }
            catch (Exception ex)
            {
                allPassed = false;
                results.Add("FAIL " + ex.Message + " | " + ex.StackTrace);
                Debug.LogException(ex);
            }
            finally
            {
                foreach (string suffix in new[] { "", ".bak", ".tmp" })
                    if (File.Exists(tempSavePath + suffix)) File.Delete(tempSavePath + suffix);
            }

            results.Insert(0, allPassed ? "PASS 전체 검증 통과" : "FAIL 일부 검증 실패");
            File.WriteAllLines(Output + "/verification.txt", results, Encoding.UTF8);
        }

        private static void VerifyRuntimeLogic(
            Scene preview,
            MilestoneDatabaseSO database,
            List<MilestoneData> milestones,
            string tempSavePath,
            List<string> results)
        {
            var root = new GameObject("AchievementVerificationRoot");
            SceneManager.MoveGameObjectToScene(root, preview);

            EventManager eventManager = root.AddComponent<EventManager>();
            ProgressionManager progression = root.AddComponent<ProgressionManager>();
            SetField(progression, "milestoneDatabase", database);
            RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicsRoot + "RelicDatabase.asset");
            RelicManager relicManager = root.AddComponent<RelicManager>();
            SetField(relicManager, "relicDatabaseSO", relicDb);
            InvokeMethod(relicManager, "Awake");
            relicManager.Initialize();

            EquipmentDataManager equipmentManager = root.AddComponent<EquipmentDataManager>();
            equipmentManager.Construct(null, progression);
            equipmentManager.Initialize();

            StageManager stageManager = root.AddComponent<StageManager>();
            var startingStage = AssetDatabase.LoadAssetAtPath<Nytherion.Data.ScriptableObjects.Stage.StageData>(DataRoot + "Stage/Stage1-1.asset")
                ?? AssetDatabase.FindAssets("t:StageData").Select(g => AssetDatabase.LoadAssetAtPath<Nytherion.Data.ScriptableObjects.Stage.StageData>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(s => s != null);
            SetField(stageManager, "startingStage", startingStage);

            progression.Construct(null, relicManager);

            GachaManager gacha = root.AddComponent<GachaManager>();
            gacha.Construct(null, null, relicManager, progression);
            MethodInfo canDrawMethod = typeof(GachaManager).GetMethod("IsRuntimeAvailable", BindingFlags.Instance | BindingFlags.NonPublic);
            Func<ScriptableObject, bool> canDraw = item => (bool)canDrawMethod.Invoke(gacha, new object[] { item });

            // 새 저장: 14종 뽑기 제외, 각 업적 달성 직후 해당 유물만 해금
            var all14Relics = milestones.Select(m => m.rewards[0].relicData).ToList();
            progression.LoadFromSaveData(new SaveData());
            Require(all14Relics.All(r => !progression.IsRelicUnlocked(r) && !canDraw(r)),
                "새 저장: 유물 14종 뽑기 제외", results);

            for (int i = 0; i < milestones.Count; i++)
            {
                progression.LoadFromSaveData(new SaveData());
                progression.CompleteMilestone(milestones[i]);
                RelicData unlocked = milestones[i].rewards[0].relicData;
                bool onlyTargetUnlocked = progression.IsRelicUnlocked(unlocked) && canDraw(unlocked) &&
                    all14Relics.Where(r => r != unlocked).All(r => !progression.IsRelicUnlocked(r) && !canDraw(r));
                Require(onlyTargetUnlocked, $"단독 해금 확인: {milestones[i].milestoneID} -> {unlocked.relicName}", results);
            }

            // PlayerHealth & PlayerSkillManager 생성
            var playerGo = new GameObject("VerifyPlayer");
            SceneManager.MoveGameObjectToScene(playerGo, preview);
            PlayerHealth playerHealth = playerGo.AddComponent<PlayerHealth>();
            InvokeMethod(playerHealth, "Awake");
            playerHealth.Construct(progression);
            playerHealth.InitializeHealth(100f);
            PlayerSkillManager playerSkillManager = playerGo.AddComponent<PlayerSkillManager>();
            playerSkillManager.Construct(progression);

            AchievementTracker tracker = new AchievementTracker(
                progression, eventManager, relicManager, equipmentManager, stageManager, playerHealth, playerSkillManager);
            tracker.Initialize();

            EnemyData knightData = AssetDatabase.LoadAssetAtPath<EnemyData>(DataRoot + "Enemy/Boss_Knight.asset");
            EnemyData demonSlimeData = AssetDatabase.LoadAssetAtPath<EnemyData>(DataRoot + "Enemy/Boss_DemonSlime.asset");
            EnemyData witchData = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Boss_Witch.asset");
            EnemyData gameMasterData = AssetDatabase.LoadAssetAtPath<EnemyData>(DataRoot + "Enemy/Boss_GameMaster.asset");
            EnemyData mobData = AssetDatabase.LoadAssetAtPath<EnemyData>(DataRoot + "Enemy/Monster_Goblin_Melee.asset");

            EnemyBase MakeEnemy(EnemyData data, bool isDummy = false)
            {
                var go = new GameObject(data != null ? data.name : "Dummy");
                SceneManager.MoveGameObjectToScene(go, preview);
                EnemyBase e = isDummy ? (EnemyBase)go.AddComponent<TrainingDummy>() : go.AddComponent<EnemyBase>();
                e.enemyData = data;
                return e;
            }

            // 훈련용 허수아비 제외 & 일반 적 처치
            progression.LoadFromSaveData(new SaveData());
            var dummy = MakeEnemy(mobData, isDummy: true);
            eventManager.TriggerEnemyDeathEvent(dummy);
            Require(progression.GetCurrentProgress("achv_kill_300") == 0, "허수아비 처치 이벤트 제외", results);

            // 벼랑 끝: 11% 실패, 10% 성공
            progression.LoadFromSaveData(new SaveData());
            var boss1 = MakeEnemy(demonSlimeData);
            playerHealth.InitializeHealth(100f);
            playerHealth.TakeDamage(89f); // 11%
            eventManager.TriggerEnemySpawned(boss1);
            eventManager.TriggerEnemyDeathEvent(boss1);
            Require(!progression.IsMilestoneCompleted("achv_low_health_boss"), "벼랑 끝 실패 사례: 체력 11%", results);
            Require(progression.IsMilestoneCompleted("achv_boss_demon_slime"), "보스 처치: 데몬 슬라임", results);

            progression.LoadFromSaveData(new SaveData());
            var boss2 = MakeEnemy(witchData);
            playerHealth.InitializeHealth(100f);
            playerHealth.TakeDamage(90f); // 10%
            eventManager.TriggerEnemySpawned(boss2);
            eventManager.TriggerEnemyDeathEvent(boss2);
            Require(progression.IsMilestoneCompleted("achv_low_health_boss"), "벼랑 끝 성공 사례: 체력 10%", results);
            Require(progression.IsMilestoneCompleted("achv_boss_witch"), "보스 처치: 마녀", results);

            // 무상처: 보호막 피해 실패, 완전 무효(블로커/무적) 성공, 보스 재시작 초기화 성공
            progression.LoadFromSaveData(new SaveData());
            var boss3 = MakeEnemy(demonSlimeData);
            playerHealth.InitializeHealth(100f);
            playerHealth.ApplyShield(50f, playerGo);
            eventManager.TriggerEnemySpawned(boss3);
            playerHealth.TakeDamage(10f); // 보호막 피해
            eventManager.TriggerEnemyDeathEvent(boss3);
            Require(!progression.IsMilestoneCompleted("achv_no_hit_boss"), "무상처 실패 사례: 보호막 피해", results);

            // 보스전 재시작 -> 완전 무효 피해(회피·프라이팬 블로커 + 무적)는 맞은 것이 아님
            var boss4 = MakeEnemy(demonSlimeData);
            playerHealth.InitializeHealth(100f);
            Func<float, Vector2, bool> blocker = (_, __) => true;
            playerHealth.RegisterDamageBlocker(blocker);
            eventManager.TriggerEnemySpawned(boss4); // 보스전 재시작으로 피격 기록 초기화
            playerHealth.TakeDamage(20f); // 블로커로 완전 무효
            playerHealth.UnregisterDamageBlocker(blocker);
            playerHealth.SetInvulnerable(true);
            playerHealth.TakeDamage(20f); // 무적으로 완전 무효
            playerHealth.SetInvulnerable(false);
            eventManager.TriggerEnemyDeathEvent(boss4);
            Require(progression.IsMilestoneCompleted("achv_no_hit_boss"), "무상처 성공 사례: 완전 무효 피해 및 재시작 초기화", results);

            // 빈손: 기사 전투 중 유물 잠시 장착 후 해제 -> 실패, 보관함만 보유(장착 0) -> 성공
            progression.LoadFromSaveData(new SaveData());
            relicManager.LoadFromSaveData(new SaveData());
            var sampleRelic = relicDb.allRelics.First(r => r != null && r.IsRuntimeAvailable);
            relicManager.AddNewRelicToStorage(sampleRelic, false);
            var storageBlock = relicManager.GetStorageBlocks().First();
            var knightFail = MakeEnemy(knightData);
            eventManager.TriggerEnemySpawned(knightFail);
            relicManager.StartDraggingFromStorage(storageBlock);
            relicManager.EndDrag(new Vector2Int(0, 0)); // 전투 중 잠깐 장착
            relicManager.UnequipFromGrid(storageBlock, new Vector2Int(0, 0)); // 사망 전 해제
            eventManager.TriggerEnemyDeathEvent(knightFail);
            Require(!progression.IsMilestoneCompleted("achv_no_relic_knight"), "빈손 실패 사례: 전투 중 유물 잠시 장착", results);
            Require(progression.IsMilestoneCompleted("achv_boss_knight"), "보스 처치: 기사", results);

            progression.LoadFromSaveData(new SaveData());
            var knightPass = MakeEnemy(knightData);
            eventManager.TriggerEnemySpawned(knightPass); // 보관함 1개, 장착 0개
            eventManager.TriggerEnemyDeathEvent(knightPass);
            Require(progression.IsMilestoneCompleted("achv_no_relic_knight"), "빈손 성공 사례: 보관함 보유·장착 0개", results);

            // 한 우물: 무기 변경 실패, 같은 무기 다른 등급 성공
            var weapons = AssetDatabase.FindAssets("t:WeaponData")
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null && w.IsRuntimeAvailable && !string.IsNullOrEmpty(w.ID))
                .Take(2).ToList();
            Require(weapons.Count >= 2, "검증용 WeaponData 2종 확보", results);
            WeaponData weaponA1 = UnityEngine.Object.Instantiate(weapons[0]);
            weaponA1.ApplyRarityStats(Rarity.Common);
            WeaponData weaponA2 = UnityEngine.Object.Instantiate(weapons[0]);
            weaponA2.ApplyRarityStats(Rarity.Epic);
            WeaponData weaponB = UnityEngine.Object.Instantiate(weapons[1]);
            weaponB.ApplyRarityStats(Rarity.Common);

            // 실패 사례: 무기 변경
            progression.LoadFromSaveData(new SaveData());
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponA1, false);
            eventManager.TriggerEnemyDeathEvent(MakeEnemy(mobData));
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponB, false);
            var gmFail = MakeEnemy(gameMasterData);
            eventManager.TriggerEnemySpawned(gmFail);
            eventManager.TriggerEnemyDeathEvent(gmFail);
            Require(!progression.IsMilestoneCompleted("achv_one_weapon_clear"), "한 우물 실패 사례: 다른 무기로 변경", results);
            Require(progression.IsMilestoneCompleted("achv_boss_game_master"), "보스 처치: 게임 마스터", results);

            // 성공 사례: 같은 무기 다른 등급
            progression.LoadFromSaveData(new SaveData());
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponA1, false);
            eventManager.TriggerEnemyDeathEvent(MakeEnemy(mobData));
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponA2, false);
            var gmPass = MakeEnemy(gameMasterData);
            eventManager.TriggerEnemySpawned(gmPass);
            eventManager.TriggerEnemyDeathEvent(gmPass);
            Require(progression.IsMilestoneCompleted("achv_one_weapon_clear"), "한 우물 성공 사례: 같은 무기 다른 등급", results);
            Require(string.IsNullOrEmpty(progression.RunFirstKillWeaponId) && !progression.RunWeaponChanged && progression.RunSkillUseCount == 0,
                "최종 클리어 판정 후 판 단위 상태 초기화", results);

            // 석상 시련: 중간 포기(이벤트 없음) 실패, 끝까지 완수 성공
            progression.LoadFromSaveData(new SaveData());
            Require(!progression.IsMilestoneCompleted("achv_statue_trial"), "시련 완수 실패 사례: 중간 포기(미완료)", results);
            eventManager.TriggerStatueTrialCompleted();
            Require(progression.IsMilestoneCompleted("achv_statue_trial"), "시련 완수 성공 사례: 마지막 단계 완수", results);

            // 수정 방어: 파괴(이벤트 없음) 실패, 방어 성공
            progression.LoadFromSaveData(new SaveData());
            Require(!progression.IsMilestoneCompleted("achv_crystal_defense"), "파수꾼 실패 사례: 수정 파괴(미완료)", results);
            eventManager.TriggerCrystalDefenseSucceeded();
            Require(progression.IsMilestoneCompleted("achv_crystal_defense"), "파수꾼 성공 사례: 방어 성공", results);

            // 주문 난사: 99회 미달성, 100회 달성, 판 초기화 후 0회
            progression.LoadFromSaveData(new SaveData());
            Action<Nytherion.GamePlay.Skills.SkillBase> raiseSkill = s =>
                typeof(PlayerSkillManager).GetField("SkillUseSucceeded", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.GetValue(playerSkillManager);
            var skillDelegate = (Action<Nytherion.GamePlay.Skills.SkillBase>)typeof(PlayerSkillManager)
                .GetField("SkillUseSucceeded", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(playerSkillManager);
            for (int i = 0; i < 99; i++) skillDelegate?.Invoke(null);
            Require(!progression.IsMilestoneCompleted("achv_skill_run_100") && progression.GetCurrentProgress("achv_skill_run_100") == 99,
                "주문 난사: 스킬 99회 미달성", results);
            // 판 초기화 -> 0회
            stageManager.ResetToStartingStage();
            Require(progression.GetCurrentProgress("achv_skill_run_100") == 0 && progression.RunSkillUseCount == 0,
                "주문 난사: 판 초기화 후 0회", results);
            // 다시 100회 달성
            for (int i = 0; i < 100; i++) skillDelegate?.Invoke(null);
            Require(progression.IsMilestoneCompleted("achv_skill_run_100"), "주문 난사: 스킬 100회 달성", results);

            // 짝 맞추기(5/6개) & 빈틈없이(14/15개)
            progression.LoadFromSaveData(new SaveData());
            relicManager.LoadFromSaveData(new SaveData());
            var seriesGroup = relicDb.allRelics
                .Where(r => r != null && r.IsRuntimeAvailable && !string.IsNullOrEmpty(r.synergySeriesId))
                .GroupBy(r => r.synergySeriesId)
                .FirstOrDefault(g => g.Count() >= 6);
            Require(seriesGroup != null, "같은 세트 유물 6개 이상 존재 확인", results);
            var setRelics = seriesGroup.Take(6).ToList();
            var otherRelics = relicDb.allRelics
                .Where(r => r != null && r.IsRuntimeAvailable && !setRelics.Contains(r))
                .Take(9).ToList();
            var all15 = setRelics.Concat(otherRelics).ToList();
            Require(all15.Count == 15, "장착 테스트용 유물 15개 확보", results);

            void EquipNext(RelicData data, int idx)
            {
                relicManager.AddNewRelicToStorage(data, false);
                var blk = relicManager.GetStorageBlocks().First(b => b.RelicId == data.relicName);
                relicManager.StartDraggingFromStorage(blk);
                relicManager.EndDrag(new Vector2Int(idx % 5, idx / 5));
            }

            for (int i = 0; i < 5; i++) EquipNext(all15[i], i);
            Require(!progression.IsMilestoneCompleted("achv_set_6") && progression.GetCurrentProgress("achv_set_6") == 5,
                "짝 맞추기: 같은 세트 5개 미달성(진행도 5)", results);
            EquipNext(all15[5], 5);
            Require(progression.IsMilestoneCompleted("achv_set_6"), "짝 맞추기: 같은 세트 6개 달성", results);

            for (int i = 6; i < 14; i++) EquipNext(all15[i], i);
            Require(!progression.IsMilestoneCompleted("achv_relic_15") && progression.GetCurrentProgress("achv_relic_15") == 14,
                "빈틈없이: 유물 14개 미달성(진행도 14)", results);
            EquipNext(all15[14], 14);
            Require(progression.IsMilestoneCompleted("achv_relic_15"), "빈틈없이: 유물 15개 달성", results);

            // 판 단위 기록 저장·재로드 유지 + 새 필드 없는 예전 저장 JSON 읽기
            progression.LoadFromSaveData(new SaveData());
            for (int i = 0; i < 37; i++) skillDelegate?.Invoke(null);
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponA1, false);
            eventManager.TriggerEnemyDeathEvent(MakeEnemy(mobData));
            var saveData = new SaveData();
            progression.PopulateSaveData(saveData);
            var saveService = new JsonSaveService(tempSavePath);
            Require(saveService.Save(saveData), "임시 세이브 저장 성공", results);
            var loaded = saveService.LoadWithResult();
            Require(loaded.IsSuccess && loaded.Data != null, "임시 세이브 재로드 성공", results);
            progression.LoadFromSaveData(loaded.Data);
            Require(progression.RunSkillUseCount == 37 &&
                progression.RunFirstKillWeaponId == weaponA1.ID &&
                !progression.RunWeaponChanged,
                "판 단위 기록 저장·재로드 유지 (스킬 37회, 첫 무기 ID, 변경 false)", results);

            // 새 필드가 없는 예전 저장 JSON 파싱 검증
            string legacyJson = "{\"currencyTypes\":[],\"currencyAmounts\":[],\"progressionState\":{\"unlockedSkills\":[],\"completedMilestones\":[\"achv_boss_knight\"],\"activeProgresses\":[],\"unlockedProjectiles\":[]}}";
            File.WriteAllText(tempSavePath, legacyJson, Encoding.UTF8);
            var legacyLoaded = saveService.LoadWithResult();
            Require(legacyLoaded.IsSuccess && legacyLoaded.Data?.progressionState != null &&
                legacyLoaded.Data.progressionState.runSkillUseCount == 0 &&
                legacyLoaded.Data.progressionState.runFirstKillWeaponId == "" &&
                !legacyLoaded.Data.progressionState.runWeaponChanged &&
                legacyLoaded.Data.progressionState.completedMilestones.Contains("achv_boss_knight"),
                "새 필드 없는 예전 저장 JSON 정상 읽기", results);

            // 씬 재진입 시뮬레이션: Dispose 후 새 Tracker 생성·구독 -> 처치 1회만 집계
            progression.LoadFromSaveData(new SaveData());
            tracker.Dispose();
            var tracker2 = new AchievementTracker(
                progression, eventManager, relicManager, equipmentManager, stageManager, playerHealth, playerSkillManager);
            tracker2.Initialize();
            eventManager.TriggerEnemyDeathEvent(MakeEnemy(mobData));
            Require(progression.GetCurrentProgress("achv_kill_300") == 1, "씬 재진입 재구독 후 1회만 집계", results);
            tracker2.Dispose();

            // 임시 F11 테스트 키: 진행 -> 달성 -> 유물 해금 -> 저장 보관본 일치 -> 되돌리기 -> 로드 시 테스트 해제
            progression.LoadFromSaveData(new SaveData());
            MilestoneData kill300 = milestones.First(m => m.milestoneID == "achv_kill_300");
            RelicData skull = kill300.rewards[0].relicData;
            var testCtrl = new AchievementDebugTestController(progression, null, null);
            Require(!progression.IsDebugTestSessionActive && !progression.IsRelicUnlocked(skull),
                "임시 테스트 초기 상태 확인", results);
            testCtrl.AdvanceTargetMilestoneQuarter(kill300);
            Require(progression.IsDebugTestSessionActive && progression.GetCurrentProgress("achv_kill_300") == 75,
                "임시 테스트 F11 1/4 진행 (300 -> 75)", results);
            testCtrl.CompleteTargetMilestone(kill300);
            Require(progression.IsMilestoneCompleted("achv_kill_300") && progression.IsRelicUnlocked(skull),
                "임시 테스트 Shift+F11 즉시 달성 및 유물 해금", results);

            var duringTestSave = new SaveData();
            progression.PopulateSaveData(duringTestSave);
            Require(duringTestSave.progressionState != null &&
                !duringTestSave.progressionState.completedMilestones.Contains("achv_kill_300") &&
                duringTestSave.progressionState.activeProgresses.Count == 0,
                "임시 테스트 중 PopulateSaveData가 보관본과 일치(테스트 기록 미저장)", results);

            testCtrl.RevertTestState();
            Require(!progression.IsDebugTestSessionActive &&
                !progression.IsMilestoneCompleted("achv_kill_300") &&
                progression.GetCurrentProgress("achv_kill_300") == 0 &&
                !progression.IsRelicUnlocked(skull),
                "임시 테스트 Ctrl+F11 되돌리기 후 원복 확인", results);

            testCtrl.AdvanceTargetMilestoneQuarter(kill300);
            Require(progression.IsDebugTestSessionActive, "임시 테스트 재진입 확인", results);
            progression.LoadFromSaveData(new SaveData());
            Require(!progression.IsDebugTestSessionActive, "실제 저장 불러오기(LoadFromSaveData) 후 테스트 상태 해제", results);

            // 페이지 이동, 끝에서 정지, 버튼 35% 불투명도, 번호표, 휠 0.15초 간격 제한 검증
            VerifyPageNavigationAndWheel(preview, progression, results);

            // 미달성 툴팁 유물 비공개·실루엣·원복·실시간 갱신 검증
            VerifyTooltipPrivacyAndLiveUpdate(preview, progression, milestones, weaponA1, results);

            // 달성 알림 동적 너비 확장 및 짧은 알림 복귀 검증
            VerifyToastDynamicWidth(preview, progression, milestones, results);

            UnityEngine.Object.DestroyImmediate(weaponA1);
            UnityEngine.Object.DestroyImmediate(weaponA2);
            UnityEngine.Object.DestroyImmediate(weaponB);
        }

        private static void VerifyPageNavigationAndWheel(Scene preview, ProgressionManager progression, List<string> results)
        {
            var navRoot = new GameObject("VerifyPageNavRoot", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(navRoot, preview);

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup));
            panelGo.transform.SetParent(navRoot.transform, false);
            var slotsGo = new GameObject("Slots", typeof(RectTransform));
            slotsGo.transform.SetParent(panelGo.transform, false);
            GameObject slotPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneSlotPrefabPath);
            for (int i = 0; i < 8; i++)
            {
                UnityEngine.Object.Instantiate(slotPrefabGo, slotsGo.transform);
            }

            var prevGo = new GameObject("Prev", typeof(RectTransform), typeof(Image), typeof(Button));
            prevGo.transform.SetParent(panelGo.transform, false);
            Button prevBtn = prevGo.GetComponent<Button>();
            prevBtn.targetGraphic = prevGo.GetComponent<Image>();

            var nextGo = new GameObject("Next", typeof(RectTransform), typeof(Image), typeof(Button));
            nextGo.transform.SetParent(panelGo.transform, false);
            Button nextBtn = nextGo.GetComponent<Button>();
            nextBtn.targetGraphic = nextGo.GetComponent<Image>();

            var labelRoot = new GameObject("PageLabel", typeof(RectTransform), typeof(Image));
            labelRoot.transform.SetParent(panelGo.transform, false);
            var labelTextGo = new GameObject("PageLabelText", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelTextGo.transform.SetParent(labelRoot.transform, false);
            TMP_Text labelText = labelTextGo.GetComponent<TextMeshProUGUI>();

            var uiRefs = navRoot.AddComponent<GameSceneUIRefs>();
            uiRefs.ProgressionMainPanel = panelGo;
            uiRefs.ProgressionSlotParent = slotsGo.transform;
            uiRefs.ProgressionPreviousPageButton = prevBtn;
            uiRefs.ProgressionNextPageButton = nextBtn;
            uiRefs.ProgressionPageLabelRoot = labelRoot;
            uiRefs.ProgressionPageLabelText = labelText;

            var controller = navRoot.AddComponent<MilestoneUIController>();
            controller.Construct(null, uiRefs, progression);
            controller.Initialize();
            controller.Open(false);

            Require(controller.CurrentPage == 0 && controller.TotalPages == 2 &&
                prevBtn.gameObject.activeSelf && !prevBtn.interactable && Mathf.Approximately(prevBtn.targetGraphic.color.a, 0.35f) &&
                nextBtn.gameObject.activeSelf && nextBtn.interactable && Mathf.Approximately(nextBtn.targetGraphic.color.a, 1f) &&
                labelRoot.activeSelf && labelText.text == "1 / 2",
                "1쪽 상태 확인 (이전 비활성 35%, 다음 활성, 번호표 1 / 2)", results);

            // 1쪽에서 위로 휠 -> 끝에서 정지(순환 안 함)
            Require(!controller.TryHandleWheelScroll(1f, 1.0f) && controller.CurrentPage == 0,
                "1쪽에서 위로 휠 정지 (순환 없음)", results);

            // 아래로 휠 -> 2쪽 이동
            Require(controller.TryHandleWheelScroll(-1f, 1.0f) && controller.CurrentPage == 1 &&
                prevBtn.interactable && Mathf.Approximately(prevBtn.targetGraphic.color.a, 1f) &&
                !nextBtn.interactable && Mathf.Approximately(nextBtn.targetGraphic.color.a, 0.35f) &&
                labelText.text == "2 / 2",
                "아래로 휠 -> 2쪽 이동 및 버튼/번호표(2 / 2) 갱신", results);

            // 2쪽에서 0.05초 뒤 위로 휠 -> 0.15초 간격 제한으로 차단
            Require(!controller.TryHandleWheelScroll(1f, 1.05f) && controller.CurrentPage == 1,
                "휠 0.15초 간격 제한 동작 확인", results);

            // 2쪽에서 0.2초 뒤 아래로 휠 -> 끝에서 정지(순환 안 함)
            Require(!controller.TryHandleWheelScroll(-1f, 1.20f) && controller.CurrentPage == 1,
                "2쪽에서 아래로 휠 정지 (순환 없음)", results);

            // 2쪽에서 0.2초 뒤 위로 휠 -> 1쪽 복귀
            Require(controller.TryHandleWheelScroll(1f, 1.20f) && controller.CurrentPage == 0 && labelText.text == "1 / 2",
                "간격 경과 후 위로 휠 -> 1쪽 복귀", results);

            // 호버 유지 + 휠 쪽 넘김 시 F11 대상·툴팁 연동 및 2쪽 빈 자리 이동 시 해제 검증
            var tooltipCanvasGo = new GameObject("VerifyNavTooltipCanvas", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(tooltipCanvasGo, preview);
            try
            {
                GameObject tooltipPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneTooltipPrefabPath);
                GameObject tooltipGo = UnityEngine.Object.Instantiate(tooltipPrefabGo, tooltipCanvasGo.transform);
                MilestoneTooltip navTooltip = tooltipGo.GetComponent<MilestoneTooltip>();

                progression.LoadFromSaveData(new SaveData());
                var all = progression.GetAllMilestones();
                var navSlots = slotsGo.GetComponentsInChildren<MilestoneSlotUI>(true);
                for (int i = 0; i < navSlots.Length; i++) navSlots[i].BindTooltip(navTooltip);
                SetField(controller, "milestoneTooltip", navTooltip);
                var testCtrl = new AchievementDebugTestController(progression, controller, uiRefs);

                // 1쪽 0번 칸 호버 -> 휠로 2쪽 이동 -> F11 대상과 툴팁이 2쪽 0번 칸(all[8])으로 유지·갱신
                navSlots[0].OnPointerEnter(null);
                Require(controller.HoveredMilestone == all[0] && testCtrl.ResolveTargetMilestone() == all[0] && navTooltip.IsVisible,
                    "1쪽 0번 칸 호버 시 F11 대상 및 전용 툴팁 확인", results);

                Require(controller.TryHandleWheelScroll(-1f, 2.00f) && controller.CurrentPage == 1,
                    "호버 중 휠로 2쪽 이동", results);
                Require(controller.HoveredMilestone == all[8] && testCtrl.ResolveTargetMilestone() == all[8] &&
                    navTooltip.IsVisible && navTooltip.NameText.text == all[8].DisplayTitle,
                    "호버 중 2쪽 이동 후 F11 대상·전용 툴팁이 새 쪽 같은 자리(achv_set_6)로 유지", results);

                // 1쪽 복귀 후 6번 칸(2쪽에서는 빈 자리) 호버 -> 휠로 2쪽 이동 -> 대상과 툴팁 모두 해제
                navSlots[0].OnPointerExit(null);
                Require(controller.TryHandleWheelScroll(1f, 2.30f) && controller.CurrentPage == 0,
                    "1쪽 복귀 확인", results);
                navSlots[6].OnPointerEnter(null);
                Require(controller.HoveredMilestone == all[6] && navTooltip.IsVisible,
                    "1쪽 6번 칸 호버 확인", results);

                Require(controller.TryHandleWheelScroll(-1f, 2.60f) && controller.CurrentPage == 1,
                    "6번 칸 호버 중 2쪽 이동", results);
                Require(!navSlots[6].gameObject.activeSelf && controller.HoveredMilestone == null && !navTooltip.IsVisible,
                    "2쪽 빈 자리 이동 시 호버 대상과 전용 툴팁 해제 확인", results);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tooltipCanvasGo);
            }

            controller.Close();
        }

        private static void VerifyUIAndKeyGuide(List<MilestoneData> milestones, List<string> results)
        {
            // GameScene UI 참조 확인
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            Require(scene.IsValid() && scene.isLoaded, "GameScene 로드 상태 확인", results);

            GameSceneUIRefs uiRefs = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            Require(uiRefs != null, "GameSceneUIRefs 존재", results);
            Require(uiRefs.ProgressionMainPanel != null &&
                uiRefs.ProgressionTitleText != null &&
                uiRefs.ProgressionCountText != null &&
                uiRefs.ProgressionSlotParent != null &&
                uiRefs.ProgressionPreviousPageButton != null &&
                uiRefs.ProgressionNextPageButton != null &&
                uiRefs.ProgressionPageLabelRoot != null &&
                uiRefs.ProgressionPageLabelText != null &&
                uiRefs.MilestoneTooltip != null &&
                uiRefs.ProgressionToastSprite != null &&
                uiRefs.ProgressionToastDoneSprite != null &&
                uiRefs.ProgressionSlotSprite != null &&
                uiRefs.ProgressionSlotDoneSprite != null &&
                uiRefs.ProgressionBarSprite != null &&
                uiRefs.ProgressionBarFillSprite != null &&
                uiRefs.ProgressionSilhouetteMaterial != null &&
                uiRefs.ProgressionBoldFont != null &&
                uiRefs.ProgressionRegularFont != null,
                "UI·번호표·전용 툴팁 및 토스트 직렬화 참조 누락 없음", results);

            // 전용 툴팁 씬 배치 확인 (612x356 기본, Sliced 0.25, 상태 칩·보상 머리말, 마지막 자식, raycastTarget/blocksRaycasts=false)
            RectTransform tooltipRect = uiRefs.MilestoneTooltip.GetComponent<RectTransform>();
            Image tooltipBg = uiRefs.MilestoneTooltip.GetComponent<Image>();
            CanvasGroup tooltipCg = uiRefs.MilestoneTooltip.GetComponent<CanvasGroup>();
            bool allTooltipRaycastOff = uiRefs.MilestoneTooltip.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget);
            Require(tooltipRect != null && tooltipRect.sizeDelta == new Vector2(MilestoneTooltip.TooltipWidth, MilestoneTooltip.BaseTooltipHeight) &&
                tooltipBg != null && tooltipBg.type == Image.Type.Sliced && Mathf.Approximately(tooltipBg.pixelsPerUnitMultiplier, 0.25f) &&
                tooltipCg != null && !tooltipCg.blocksRaycasts && allTooltipRaycastOff &&
                uiRefs.MilestoneTooltip.StatusChipImage != null && uiRefs.MilestoneTooltip.RewardHeaderText != null &&
                uiRefs.MilestoneTooltip.transform.parent == uiRefs.ProgressionMainPanel.transform &&
                uiRefs.MilestoneTooltip.transform.GetSiblingIndex() == uiRefs.ProgressionMainPanel.transform.childCount - 1,
                "전용 툴팁 V11 씬 배치 확인 (612x356 Sliced 0.25, 상태 칩, 최상단 자식, raycastTarget/blocksRaycasts=false)", results);

            // 책 6배 크기 및 1920x1080 화면 안 배치 확인 (버튼·번호표 포함)
            RectTransform bookRect = uiRefs.ProgressionMainPanel.GetComponent<RectTransform>();
            Require(bookRect != null && bookRect.sizeDelta == BookSize && bookRect.localScale == Vector3.one &&
                BookSize.x <= 1920f && BookSize.y <= 1080f,
                $"책 6배 크기({BookSize.x}x{BookSize.y}, localScale=1) 1920x1080 내부 확인", results);

            float bookLeft = (1920f - BookSize.x) * 0.5f;
            float bookTop = (1080f - BookSize.y) * 0.5f;
            RectTransform prevRect = uiRefs.ProgressionPreviousPageButton.GetComponent<RectTransform>();
            RectTransform nextRect = uiRefs.ProgressionNextPageButton.GetComponent<RectTransform>();
            RectTransform labelRect = uiRefs.ProgressionPageLabelRoot.GetComponent<RectTransform>();
            Image labelBgImg = uiRefs.ProgressionPageLabelRoot.GetComponent<Image>();

            Require(prevRect.anchoredPosition == PrevArrowPosition && prevRect.sizeDelta == PageArrowSize &&
                uiRefs.ProgressionPreviousPageButton.transition == Selectable.Transition.SpriteSwap &&
                uiRefs.ProgressionPreviousPageButton.spriteState.highlightedSprite != null &&
                uiRefs.ProgressionPreviousPageButton.navigation.mode == Navigation.Mode.None &&
                bookLeft + prevRect.anchoredPosition.x >= 0f,
                "이전 쪽 버튼 위치·크기·SpriteSwap·Navigation None·화면 내부 확인", results);

            Require(nextRect.anchoredPosition == NextArrowPosition && nextRect.sizeDelta == PageArrowSize &&
                uiRefs.ProgressionNextPageButton.transition == Selectable.Transition.SpriteSwap &&
                uiRefs.ProgressionNextPageButton.spriteState.highlightedSprite != null &&
                uiRefs.ProgressionNextPageButton.navigation.mode == Navigation.Mode.None &&
                bookLeft + nextRect.anchoredPosition.x + nextRect.sizeDelta.x <= 1920f,
                "다음 쪽 버튼 위치·크기·SpriteSwap·Navigation None·화면 내부 확인", results);

            Require(labelRect.anchoredPosition == PageLabelPosition && labelRect.sizeDelta == PageLabelSize &&
                labelBgImg != null && !labelBgImg.raycastTarget &&
                !uiRefs.ProgressionPageLabelText.raycastTarget &&
                bookTop - labelRect.anchoredPosition.y + labelRect.sizeDelta.y <= 1080f,
                "쪽 번호표 위치·크기·raycastTarget=false·화면 내부 확인", results);

            var slots = uiRefs.ProgressionSlotParent.GetComponentsInChildren<MilestoneSlotUI>(true);
            Require(slots.Length == 8, "책 슬롯 8칸 배치 확인 (" + slots.Length + "칸)", results);

            // 1쪽 8칸 / 2쪽 6칸 페이지 분배 및 한/영 글자 넘침 검증
            int page1Count = Mathf.Min(8, milestones.Count);
            int page2Count = Mathf.Max(0, milestones.Count - 8);
            Require(page1Count == 8 && page2Count == 6, $"페이지 분배 확인 (1쪽 {page1Count}칸, 2쪽 {page2Count}칸)", results);

            MilestoneSlotUI sampleSlot = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneSlotPrefabPath)?.GetComponent<MilestoneSlotUI>();
            Require(sampleSlot != null && sampleSlot.TitleText != null && sampleSlot.ConditionText != null, "MilestoneSlot 프리팹 텍스트 컴포넌트 확인", results);
            float titleMaxWidth = sampleSlot.TitleText.rectTransform.sizeDelta.x;
            float condMaxWidth = sampleSlot.ConditionText.rectTransform.sizeDelta.x;
            for (int i = 0; i < Specs.Length; i++)
            {
                AchievementSpec spec = Specs[i];
                Vector2 titleKr = sampleSlot.TitleText.GetPreferredValues(spec.TitleKr);
                Vector2 condKr = sampleSlot.ConditionText.GetPreferredValues(spec.ConditionKr);
                Vector2 titleEn = sampleSlot.TitleText.GetPreferredValues(spec.TitleEn);
                Vector2 condEn = sampleSlot.ConditionText.GetPreferredValues(spec.ConditionEn);
                Require(titleKr.x <= titleMaxWidth && condKr.x <= condMaxWidth &&
                    titleEn.x <= titleMaxWidth && condEn.x <= condMaxWidth,
                    $"한/영 글자 넘침 없음: {spec.Id} (KR {titleKr.x:0.#}/{condKr.x:0.#}, EN {titleEn.x:0.#}/{condEn.x:0.#} <= {titleMaxWidth})", results);
            }

            // KeyGuideHUD 프리팹 검증 (4개 아이콘, -90/-30/30/90, 48x54, raycastTarget=false)
            GameObject keyGuidePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeyGuidePrefabPath);
            Require(keyGuidePrefab != null, "KeyGuideHUD 프리팹 로드", results);
            var expected = new (string name, float x)[]
            {
                ("Inventory", -90f),
                ("Relic", -30f),
                ("Skill", 30f),
                ("Progression", 90f),
            };
            foreach (var e in expected)
            {
                Transform child = keyGuidePrefab.transform.Find(e.name);
                RectTransform rect = child as RectTransform;
                Image img = child != null ? child.GetComponent<Image>() : null;
                Require(rect != null && img != null && img.sprite != null &&
                    !img.raycastTarget &&
                    rect.sizeDelta == new Vector2(48f, 54f) &&
                    Mathf.Approximately(rect.anchoredPosition.x, e.x),
                    $"KeyGuideHUD 아이콘 확인: {e.name} (x={e.x}, 48x54, raycastTarget=false)", results);
            }
        }

        private static void VerifyTooltipPrivacyAndLiveUpdate(
            Scene preview,
            ProgressionManager progression,
            List<MilestoneData> milestones,
            WeaponData sampleItem,
            List<string> results)
        {
            var previousTooltipPanel = Nytherion.UI.Components.TooltipPanel.Instance;
            SupportedLanguage previousLang = LocalizationText.CurrentLanguage;
            var root = new GameObject("VerifyTooltipRoot", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, preview);

            try
            {
                Canvas canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                RectTransform canvasRect = root.GetComponent<RectTransform>();
                canvasRect.sizeDelta = new Vector2(1920f, 1080f);

                // TooltipPanel이 업적 칸에서 호출되지 않는지 감시용 더미 인스턴스
                var dummyTpGo = new GameObject("DummyTooltipPanel", typeof(RectTransform));
                dummyTpGo.transform.SetParent(root.transform, false);
                var dummyPanel = new GameObject("Panel", typeof(RectTransform));
                dummyPanel.transform.SetParent(dummyTpGo.transform, false);
                var dummyCg = dummyTpGo.AddComponent<CanvasGroup>();
                var dummyName = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
                dummyName.transform.SetParent(dummyPanel.transform, false);
                var dummyDesc = new GameObject("Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
                dummyDesc.transform.SetParent(dummyPanel.transform, false);
                var dummyImg = new GameObject("Img", typeof(RectTransform), typeof(Image));
                dummyImg.transform.SetParent(dummyPanel.transform, false);
                typeof(Nytherion.UI.Components.TooltipPanel)
                    .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                    .SetValue(null, null);
                var dummyTp = dummyTpGo.AddComponent<Nytherion.UI.Components.TooltipPanel>();
                SetField(dummyTp, "panel", dummyPanel);
                SetField(dummyTp, "canvasGroup", dummyCg);
                SetField(dummyTp, "nameText", dummyName.GetComponent<TextMeshProUGUI>());
                SetField(dummyTp, "descriptionText", dummyDesc.GetComponent<TextMeshProUGUI>());
                SetField(dummyTp, "itemImage", dummyImg.GetComponent<Image>());
                dummyTp.Initialize();
                Require(!dummyPanel.activeSelf, "감시용 TooltipPanel 초기 비활성 확인", results);

                // 전용 MilestoneTooltip 프리팹 인스턴스 생성
                GameObject tooltipPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneTooltipPrefabPath);
                Require(tooltipPrefabGo != null, "MilestoneTooltip 프리팹 로드", results);
                GameObject tooltipGo = UnityEngine.Object.Instantiate(tooltipPrefabGo, root.transform);
                MilestoneTooltip tooltip = tooltipGo.GetComponent<MilestoneTooltip>();
                Material silhouetteMat = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);

                var allRelicNamesKr = milestones
                    .Select(m => m.rewards[0].relicData?.koreanName)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct().ToList();
                var allRelicNamesEn = milestones
                    .Select(m => m.rewards[0].relicData?.EnglishName)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct().ToList();

                // V11 실제 글자 잉크 영역 계측 (14종 x 한/영 x 미달성/달성)
                // Progression_Tooltip.png (153x89, 4x=612x356): 구분선 하단 y=112, 보상 칸 상단 y=180+k (높이-176)
                const float dividerBottomY = 112f;
                const float rewardBoxFromBottom = 176f;
                var metricLines = new List<string>();
                var layoutIssues = new List<string>();
                float minAboveGap = float.MaxValue, maxAboveGap = float.MinValue;
                float minBelowGap = float.MaxValue, maxBelowGap = float.MinValue;

                bool TryMeasureInkY(TextMeshProUGUI tmp, out float topFromRoot, out float bottomFromRoot, out int lineCount)
                {
                    tmp.ForceMeshUpdate(true, true);
                    TMP_TextInfo info = tmp.textInfo;
                    lineCount = info.lineCount;
                    float rectTopFromRoot = -tmp.rectTransform.anchoredPosition.y;
                    float minY = float.MaxValue;
                    float maxY = float.MinValue;
                    for (int c = 0; c < info.characterCount; c++)
                    {
                        TMP_CharacterInfo ch = info.characterInfo[c];
                        if (!ch.isVisible) continue;
                        float charTop = rectTopFromRoot - ch.topLeft.y;
                        float charBot = rectTopFromRoot - ch.bottomLeft.y;
                        if (charTop < minY) minY = charTop;
                        if (charBot > maxY) maxY = charBot;
                    }
                    if (minY == float.MaxValue)
                    {
                        topFromRoot = bottomFromRoot = rectTopFromRoot;
                        return false;
                    }
                    topFromRoot = minY;
                    bottomFromRoot = maxY;
                    return true;
                }

                foreach (SupportedLanguage lang in new[] { SupportedLanguage.Korean, SupportedLanguage.English })
                {
                    LocalizationText.SetTemporaryLanguage(lang);
                    var forbiddenNames = lang == SupportedLanguage.Korean ? allRelicNamesKr : allRelicNamesEn;

                    for (int i = 0; i < milestones.Count; i++)
                    {
                        MilestoneData m = milestones[i];
                        RelicData relic = m.rewards[0].relicData;
                        string expectedName = lang == SupportedLanguage.Korean ? relic.koreanName : relic.EnglishName;

                        foreach (bool done in new[] { false, true })
                        {
                            tooltip.Show(null, m, done, done ? m.targetValue : 0, m.targetValue, silhouetteMat);

                            if (!done)
                            {
                                bool leaked = forbiddenNames.Any(n =>
                                    tooltip.RewardText.text.Contains(n) || tooltip.DescriptionText.text.Contains(n));
                                Require(!leaked && tooltip.RewardText.text == "???",
                                    $"미달성 전용 툴팁 유물 비공개 ({lang}, {m.milestoneID})", null);
                                Require(tooltip.IconImage.material == silhouetteMat &&
                                    tooltip.IconImage.color == (Color)SilhouetteColor,
                                    $"미달성 전용 툴팁 실루엣 적용 ({lang}, {m.milestoneID})", null);
                            }
                            else
                            {
                                Require(tooltip.RewardText.text == expectedName,
                                    $"달성 전용 툴팁 유물 이름 표시 ({lang}, {m.milestoneID})", null);
                                Require(tooltip.IconImage.material == tooltip.IconImage.defaultMaterial &&
                                    tooltip.IconImage.color == Color.white,
                                    $"달성 전용 툴팁 원래 색 아이콘 ({lang}, {m.milestoneID})", null);
                            }

                            Vector2 namePref = tooltip.NameText.GetPreferredValues(tooltip.NameText.text);
                            Vector2 chipPref = tooltip.StatusText.GetPreferredValues(tooltip.StatusText.text);
                            Vector2 rewardPref = tooltip.RewardText.GetPreferredValues(tooltip.RewardText.text);
                            if (namePref.x > 350f)
                                layoutIssues.Add($"이름 넘침 ({lang},{m.milestoneID}): {namePref.x:0.#}/350");
                            if (chipPref.x > 140f)
                                layoutIssues.Add($"칩 넘침 ({lang},{m.milestoneID},done={done}): {chipPref.x:0.#}/140");
                            if (rewardPref.x > 380f)
                                layoutIssues.Add($"유물 이름 넘침 ({lang},{m.milestoneID},done={done}): \"{tooltip.RewardText.text}\" {rewardPref.x:0.#}/380");

                            TryMeasureInkY(tooltip.DescriptionText, out float descTop, out float descBot, out int descLines);
                            float height = tooltip.CurrentHeight;
                            float rewardBoxTopY = height - rewardBoxFromBottom;
                            float gapAbove = descTop - dividerBottomY;
                            float gapBelow = rewardBoxTopY - descBot;
                            float gapDiff = Mathf.Abs(gapAbove - gapBelow);

                            if (gapAbove < minAboveGap) minAboveGap = gapAbove;
                            if (gapAbove > maxAboveGap) maxAboveGap = gapAbove;
                            if (gapBelow < minBelowGap) minBelowGap = gapBelow;
                            if (gapBelow > maxBelowGap) maxBelowGap = gapBelow;

                            metricLines.Add($"{lang} {m.milestoneID} done={done}: lines={descLines}, h={height:0}, aboveDiv={gapAbove:0.#}, belowBox={gapBelow:0.#}, diff={gapDiff:0.#}, nameW={namePref.x:0.#}/350, chipW={chipPref.x:0.#}/140, rewardW={rewardPref.x:0.#}/380");

                            if (descLines > 3)
                                layoutIssues.Add($"설명 3줄 초과 ({lang},{m.milestoneID}): {descLines}줄");
                            if (gapAbove < 16f || gapBelow < 16f || gapDiff > 8f)
                                layoutIssues.Add($"설명 여백 ({lang},{m.milestoneID},done={done}): above={gapAbove:0.#}, below={gapBelow:0.#}, diff={gapDiff:0.#}");
                        }
                    }
                }

                metricLines.Insert(0, $"[V11 요약] aboveDiv=[{minAboveGap:0.#}..{maxAboveGap:0.#}] (>=16), belowBox=[{minBelowGap:0.#}..{maxBelowGap:0.#}] (>=16), issues={layoutIssues.Count}");
                File.WriteAllLines(Output + "/tooltip-metrics.txt", metricLines, Encoding.UTF8);

                Require(layoutIssues.Count == 0,
                    "14종 x 한/영 x 미달성/달성 V11 실제 글자 여백(>=16px, 차<=8px)·한 줄·3줄 이내 검증" +
                    (layoutIssues.Count > 0 ? " -> " + string.Join(" | ", layoutIssues.Take(5)) : ""), results);
                results.Add("PASS 14종 한/영 미달성 전용 툴팁 유물 비공개(???) 및 실루엣 적용");
                results.Add("PASS 14종 한/영 달성 전용 툴팁 유물 이름 및 원래 색 아이콘 표시");

                // 2줄 툴팁 -> 1줄 툴팁 전환 시 높이 축소 확인 (392 -> 356)
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                MilestoneData twoLineM = milestones.First(m => m.milestoneID == "achv_one_weapon_clear");
                MilestoneData oneLineM = milestones.First(m => m.milestoneID == "achv_boss_knight");
                tooltip.Show(null, twoLineM, false, 0, 1, silhouetteMat);
                float h2 = tooltip.CurrentHeight;
                tooltip.Show(null, oneLineM, false, 0, 1, silhouetteMat);
                float h1 = tooltip.CurrentHeight;
                Require(Mathf.Approximately(h2, 392f) && Mathf.Approximately(h1, 356f),
                    $"2줄 -> 1줄 툴팁 높이 축소 확인 ({h2:0}px -> {h1:0}px)", results);

                // 화면 네 모서리에서 툴팁이 캔버스 밖으로 나가지 않는지 검증
                RectTransform tRect = (RectTransform)tooltip.transform;
                Vector2[] corners = { new Vector2(0f, 0f), new Vector2(1920f, 0f), new Vector2(0f, 1080f), new Vector2(1920f, 1080f) };
                foreach (Vector2 c in corners)
                {
                    tooltip.UpdatePositionForPointer(c);
                    Vector3 localPos = canvasRect.InverseTransformPoint(tRect.position);
                    float left = localPos.x;
                    float right = localPos.x + tRect.rect.width * tRect.localScale.x;
                    float top = localPos.y;
                    float bottom = localPos.y - tRect.rect.height * tRect.localScale.y;
                    Require(left >= canvasRect.rect.xMin - 0.1f && right <= canvasRect.rect.xMax + 0.1f &&
                        bottom >= canvasRect.rect.yMin - 0.1f && top <= canvasRect.rect.yMax + 0.1f,
                        $"전용 툴팁 화면 경계 유지 (커서 {c.x:0},{c.y:0})", results);
                }

                // 소유 칸 처리 + 호버 실시간 갱신 + TooltipPanel 미호출 검증
                GameObject slotPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneSlotPrefabPath);
                MilestoneSlotUI slotA = UnityEngine.Object.Instantiate(slotPrefabGo, root.transform).GetComponent<MilestoneSlotUI>();
                MilestoneSlotUI slotB = UnityEngine.Object.Instantiate(slotPrefabGo, root.transform).GetComponent<MilestoneSlotUI>();
                slotA.BindTooltip(tooltip);
                slotB.BindTooltip(tooltip);

                progression.LoadFromSaveData(new SaveData());
                MilestoneData mA = milestones.First(m => m.milestoneID == "achv_kill_300");
                MilestoneData mB = milestones.First(m => m.milestoneID == "achv_boss_knight");
                RelicData relicA = mA.rewards[0].relicData;
                slotA.Bind(mA, progression);
                slotB.Bind(mB, progression);
                tooltip.Hide();

                progression.AddProgress(mA, 10);
                Require(!tooltip.IsVisible, "호버하지 않은 칸 진행 시 전용 툴팁 미표시", results);

                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                slotA.OnPointerEnter(null);
                Require(tooltip.IsVisible && tooltip.Owner == slotA && tooltip.RewardText.text.Contains("???"),
                    "칸 A 호버 시 전용 툴팁 표시 확인", results);

                // 칸 A -> 칸 B 이동 후 칸 A의 늦은 OnPointerExit가 칸 B 툴팁을 숨기지 않음
                slotB.OnPointerEnter(null);
                Require(tooltip.IsVisible && tooltip.Owner == slotB && tooltip.CurrentMilestone == mB,
                    "칸 B 이동 시 소유 칸 전환 확인", results);
                slotA.OnPointerExit(null);
                Require(tooltip.IsVisible && tooltip.Owner == slotB,
                    "이전 칸 A의 늦은 Exit가 칸 B 툴팁을 숨기지 않음", results);
                slotB.OnPointerExit(null);
                Require(!tooltip.IsVisible, "소유 칸 B Exit 시 전용 툴팁 숨김", results);

                // 호버 중 F11 달성 및 Ctrl+F11 되돌리기 즉시 갱신
                slotA.OnPointerEnter(null);
                var testCtrl = new AchievementDebugTestController(progression, null, null);
                testCtrl.CompleteTargetMilestone(mA);
                Require(tooltip.IsVisible && tooltip.RewardText.text.Contains(relicA.koreanName) &&
                    tooltip.IconImage.color == Color.white,
                    "호버 중 달성(F11 테스트 포함) 시 전용 툴팁 즉시 갱신", results);

                testCtrl.RevertTestState();
                slotA.UpdateProgressUI(progression);
                Require(tooltip.IsVisible && tooltip.RewardText.text.Contains("???") &&
                    tooltip.IconImage.material == silhouetteMat && tooltip.IconImage.color == (Color)SilhouetteColor,
                    "호버 중 Ctrl+F11 되돌리기 시 전용 툴팁 실루엣·??? 복귀", results);

                slotA.OnPointerExit(null);
                Require(!dummyPanel.activeSelf, "업적 칸 동작 전체에서 TooltipPanel 미호출 확인", results);
            }
            finally
            {
                LocalizationText.SetTemporaryLanguage(previousLang);
                UnityEngine.Object.DestroyImmediate(root);
                typeof(Nytherion.UI.Components.TooltipPanel)
                    .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                    .SetValue(null, previousTooltipPanel);
            }
        }

        private static void VerifyToastDynamicWidth(
            Scene preview,
            ProgressionManager progression,
            List<MilestoneData> milestones,
            List<string> results)
        {
            SupportedLanguage previousLang = LocalizationText.CurrentLanguage;
            var toastImp = AssetImporter.GetAtPath(BookArtRoot + "Progression_Toast.png") as TextureImporter;
            var toastDoneImp = AssetImporter.GetAtPath(BookArtRoot + "Progression_Toast_Done.png") as TextureImporter;
            var expectedBorder = new Vector4(17f, 0f, 17f, 0f);
            Require(toastImp != null && toastImp.spriteBorder == expectedBorder &&
                toastDoneImp != null && toastDoneImp.spriteBorder == expectedBorder,
                "Progression_Toast / Progression_Toast_Done 스프라이트 border(17,0,17,0) 확인", results);

            var root = new GameObject("VerifyToastWidthRoot");
            SceneManager.MoveGameObjectToScene(root, preview);
            MilestoneNotificationController notif = null;
            try
            {
                var uiRefs = root.AddComponent<GameSceneUIRefs>();
                uiRefs.ProgressionToastSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BookArtRoot + "Progression_Toast.png");
                uiRefs.ProgressionToastDoneSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BookArtRoot + "Progression_Toast_Done.png");
                uiRefs.ProgressionSlotSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BookArtRoot + "Progression_Slot.png");
                uiRefs.ProgressionSlotDoneSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BookArtRoot + "Progression_Slot_Done.png");
                uiRefs.ProgressionBarSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BookArtRoot + "Progression_Bar.png");
                uiRefs.ProgressionBarFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BookArtRoot + "Progression_BarFill.png");
                uiRefs.ProgressionSilhouetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);
                uiRefs.ProgressionBoldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
                uiRefs.ProgressionRegularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);

                progression.LoadFromSaveData(new SaveData());
                notif = new MilestoneNotificationController(progression, uiRefs);
                notif.Initialize();

                var toastCanvasObj = typeof(MilestoneNotificationController)
                    .GetField("canvasObject", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(notif) as GameObject;
                if (toastCanvasObj != null)
                {
                    SceneManager.MoveGameObjectToScene(toastCanvasObj, preview);
                }

                var panelBg = typeof(MilestoneNotificationController)
                    .GetField("panelBackground", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(notif) as Image;
                Require(panelBg != null && panelBg.type == Image.Type.Sliced &&
                    Mathf.Approximately(panelBg.pixelsPerUnitMultiplier, 0.25f),
                    "토스트 배경 Image.Type.Sliced 및 pixelsPerUnitMultiplier=0.25 확인", results);

                MethodInfo showCompleted = typeof(MilestoneNotificationController)
                    .GetMethod("ShowCompleted", BindingFlags.Instance | BindingFlags.NonPublic);

                // 긴 영어 달성 알림 (Shadow Clone Magic Book) -> 480 초과, 8의 배수, <= 720
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                MilestoneData longM = milestones.First(m => m.milestoneID == "achv_boss_game_master");
                showCompleted.Invoke(notif, new object[] { longM });
                float longWidth = notif.CurrentToastWidth;
                Require(longWidth > MilestoneNotificationController.BaseToastWidth &&
                    longWidth <= MilestoneNotificationController.MaxToastWidth &&
                    Mathf.Approximately(longWidth % 8f, 0f),
                    $"긴 달성 알림 너비 확장 확인 (Shadow Clone Magic Book -> {longWidth:0}px)", results);

                // 이어서 짧은 알림 -> 기본 480으로 복귀
                MilestoneData shortM = milestones.First(m => m.milestoneID == "achv_boss_knight");
                showCompleted.Invoke(notif, new object[] { shortM });
                float shortWidth = notif.CurrentToastWidth;
                Require(Mathf.Approximately(shortWidth, MilestoneNotificationController.BaseToastWidth),
                    $"짧은 달성 알림 너비 복귀 확인 ({longWidth:0}px -> {shortWidth:0}px)", results);
            }
            finally
            {
                notif?.Dispose();
                LocalizationText.SetTemporaryLanguage(previousLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void WriteToastVerificationReport(List<MilestoneData> milestones, List<string> results)
        {
            const float baseWidth = MilestoneNotificationController.BaseToastWidth;          // 480
            const float maxWidth = MilestoneNotificationController.MaxToastWidth;            // 720
            const float textStartX = MilestoneNotificationController.ToastTextStartX;        // 152
            const float innerRightInset = MilestoneNotificationController.ToastInnerRightInset; // 52
            const float minRightGap = MilestoneNotificationController.ToastMinRightGap;      // 16
            const float progressAreaW = 244f; // 152 ~ 396 (안쪽 끝 428까지 32px 여백)
            const float toastFontSize = 24f;

            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            var lines = new List<string>();
            var overflows = new List<string>();
            float maxActualWidth = baseWidth;

            var temp = new GameObject("ToastMeasureTemp", typeof(RectTransform), typeof(Canvas));
            Scene measurePreview = EditorSceneManager.NewPreviewScene();
            SceneManager.MoveGameObjectToScene(temp, measurePreview);
            try
            {
                var boldGo = new GameObject("Bold", typeof(RectTransform), typeof(TextMeshProUGUI));
                boldGo.transform.SetParent(temp.transform, false);
                var boldTmp = boldGo.GetComponent<TextMeshProUGUI>();
                boldTmp.font = boldFont;
                boldTmp.fontSize = toastFontSize;
                boldTmp.enableWordWrapping = false;

                var regGo = new GameObject("Reg", typeof(RectTransform), typeof(TextMeshProUGUI));
                regGo.transform.SetParent(temp.transform, false);
                var regTmp = regGo.GetComponent<TextMeshProUGUI>();
                regTmp.font = regularFont;
                regTmp.fontSize = toastFontSize;
                regTmp.enableWordWrapping = false;

                lines.Add($"[토스트 동적 너비(480~720, 8px 단위, 폰트 {toastFontSize}) 테두리 여백 계측]");
                lines.Add($"기준: 시작 x={textStartX}, 안쪽 끝=너비-{innerRightInset}, 최소 여백>={minRightGap}px");
                lines.Add("=== 14종 달성 알림 (KR / EN) ===");

                for (int i = 0; i < Specs.Length; i++)
                {
                    AchievementSpec spec = Specs[i];
                    MilestoneData m = milestones.FirstOrDefault(x => x.milestoneID == spec.Id);
                    RelicData relic = m?.rewards?.FirstOrDefault(r => r != null && r.rewardType == RewardType.RelicUnlock)?.relicData;
                    string relicKr = relic != null && !string.IsNullOrWhiteSpace(relic.koreanName) ? relic.koreanName : (relic != null ? relic.relicName : "");
                    string relicEn = relic != null ? relic.EnglishName : "";

                    string unlockKr = $"{relicKr} 해금";
                    string unlockEn = relicEn;

                    float titleKrW = boldTmp.GetPreferredValues(spec.TitleKr).x;
                    float unlockKrW = regTmp.GetPreferredValues(unlockKr).x;
                    float widthKr = MilestoneNotificationController.ComputeCompletedToastWidth(Mathf.Max(titleKrW, unlockKrW));
                    float innerRightKr = widthKr - innerRightInset;
                    float gapKr = innerRightKr - (textStartX + Mathf.Max(titleKrW, unlockKrW));
                    bool okKr = gapKr >= minRightGap && widthKr <= maxWidth;
                    if (widthKr > maxActualWidth) maxActualWidth = widthKr;
                    if (!okKr) overflows.Add($"[달성 KR] {spec.Id}: width={widthKr}, gap={gapKr:0.#}");

                    float titleEnW = boldTmp.GetPreferredValues(spec.TitleEn).x;
                    float unlockEnW = regTmp.GetPreferredValues(unlockEn).x;
                    float widthEn = MilestoneNotificationController.ComputeCompletedToastWidth(Mathf.Max(titleEnW, unlockEnW));
                    float innerRightEn = widthEn - innerRightInset;
                    float gapEn = innerRightEn - (textStartX + Mathf.Max(titleEnW, unlockEnW));
                    bool okEn = gapEn >= minRightGap && widthEn <= maxWidth;
                    if (widthEn > maxActualWidth) maxActualWidth = widthEn;
                    if (!okEn) overflows.Add($"[달성 EN] {spec.Id}: width={widthEn}, gap={gapEn:0.#}");

                    lines.Add($"  {spec.Id}:");
                    lines.Add($"    KR w={widthKr:0} (안쪽={innerRightKr:0}) | 제목 \"{spec.TitleKr}\"({titleKrW:0.#}) | 해금 \"{unlockKr}\"({unlockKrW:0.#}) | 여백={gapKr:0.#} ({(okKr ? "OK" : "OVERFLOW")})");
                    lines.Add($"    EN w={widthEn:0} (안쪽={innerRightEn:0}) | 제목 \"{spec.TitleEn}\"({titleEnW:0.#}) | 해금 \"{unlockEn}\"({unlockEnW:0.#}) | 여백={gapEn:0.#} ({(okEn ? "OK" : "OVERFLOW")})");
                }

                lines.Add("=== 진행 알림 (고정 너비 480, 안쪽 끝 428, 막대 끝 398, 제목+숫자 끝 396) ===");
                foreach (AchievementSpec spec in Specs.Where(s => s.Target > 1))
                {
                    int sample = Mathf.Max(1, (spec.Target * 3) / 4);
                    string prog = $"{sample} / {spec.Target}";
                    float progW = regTmp.GetPreferredValues(prog).x;
                    float titleKrW = boldTmp.GetPreferredValues(spec.TitleKr).x;
                    float titleEnW = boldTmp.GetPreferredValues(spec.TitleEn).x;

                    float gapKr = progressAreaW - (titleKrW + progW);
                    float gapEn = progressAreaW - (titleEnW + progW);
                    bool okKr = gapKr >= 0f && (textStartX + progressAreaW) <= (baseWidth - innerRightInset - minRightGap);
                    bool okEn = gapEn >= 0f && (textStartX + progressAreaW) <= (baseWidth - innerRightInset - minRightGap);

                    if (!okKr) overflows.Add($"[진행 KR] {spec.Id}: \"{spec.TitleKr}\"({titleKrW:0.#}) + \"{prog}\"({progW:0.#})");
                    if (!okEn) overflows.Add($"[진행 EN] {spec.Id}: \"{spec.TitleEn}\"({titleEnW:0.#}) + \"{prog}\"({progW:0.#})");

                    lines.Add($"  {spec.Id} ({prog}, numW={progW:0.#}):");
                    lines.Add($"    KR \"{spec.TitleKr}\"({titleKrW:0.#}) + num({progW:0.#}) = {titleKrW + progW:0.#}/{progressAreaW}, 사이여백={gapKr:0.#} ({(okKr ? "OK" : "OVERLAP")})");
                    lines.Add($"    EN \"{spec.TitleEn}\"({titleEnW:0.#}) + num({progW:0.#}) = {titleEnW + progW:0.#}/{progressAreaW}, 사이여백={gapEn:0.#} ({(okEn ? "OK" : "OVERLAP")})");
                }

                lines.Add($"=== 요약 (최대 실제 너비={maxActualWidth:0}px, 1920x1080 x=[{(1920f - maxActualWidth) * 0.5f:0}, {(1920f + maxActualWidth) * 0.5f:0}], y=[148, 300]) ===");
                if (overflows.Count == 0)
                {
                    lines.Add("PASS 넘침/겹침 0건 (Shadow Clone Magic Book 포함 전부 말줄임 없이 테두리 여백 >= 16px 확보)");
                }
                else
                {
                    lines.Add($"FAIL 넘침/겹침 {overflows.Count}건:");
                    lines.AddRange(overflows.Select(o => "  - " + o));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
                EditorSceneManager.ClosePreviewScene(measurePreview);
            }

            File.WriteAllLines(Output + "/toast-verification.txt", lines, Encoding.UTF8);
            Require(overflows.Count == 0, $"토스트 한/영 14종 테두리 여백(>=16px) 및 넘침 0건 (최대 너비 {maxActualWidth:0}px)", results);
        }

        private static void CountSceneObjects(Scene scene, out int rootCount, out int totalCount)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            rootCount = roots.Length;
            totalCount = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null)
                {
                    totalCount += roots[i].GetComponentsInChildren<Transform>(true).Length;
                }
            }
        }

        private static void CleanupLeftoverToastAndInspectScene()
        {
            Directory.CreateDirectory(Output);
            var report = new StringBuilder();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                report.AppendLine("FAIL GameScene이 열려 있지 않음");
                File.WriteAllText(Output + "/cleanup-scene.txt", report.ToString(), Encoding.UTF8);
                return;
            }

            report.AppendLine($"[정리 전 상태] isDirty={scene.isDirty}");
            GameObject[] roots = scene.GetRootGameObjects();
            report.AppendLine($"[정리 전 루트 수] {roots.Length}");

            var removedToasts = new List<GameObject>();
            var suspicious = new List<string>();
            string[] knownVerifyPrefixes =
            {
                "AchievementVerificationRoot", "VerifyPlayer", "VerifyPageNavRoot",
                "VerifyTooltipRoot", "VerifyNavTooltip", "VerifyToastWidthRoot",
                "ToastMeasureTemp", "AchievementDebugTestBanner", "Skill Relic Milestone Verification"
            };

            foreach (GameObject root in roots)
            {
                if (root == null) continue;
                if (root.name == "MilestoneNotificationHUD")
                {
                    removedToasts.Add(root);
                    string comps = string.Join(", ", root.GetComponents<Component>().Select(c => c != null ? c.GetType().Name : "null"));
                    var childList = new List<string>();
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == root.transform) continue;
                        string cNames = string.Join(",", t.GetComponents<Component>().Select(c => c != null ? c.GetType().Name : "null"));
                        childList.Add($"{t.name}[{cNames}]");
                    }
                    report.AppendLine($"  - 제거 대상: {root.name} | Components=({comps}) | Children=({string.Join("; ", childList)})");
                }
                else if (knownVerifyPrefixes.Any(p => root.name.StartsWith(p, StringComparison.Ordinal)))
                {
                    suspicious.Add($"루트: {root.name}");
                }
            }

            // ProgressionPanel 자식 점검 (AchievementDebugTestBanner 등 확인)
            GameSceneUIRefs uiRefs = roots
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            var panelChildNames = new List<string>();
            if (uiRefs != null && uiRefs.ProgressionMainPanel != null)
            {
                Transform pt = uiRefs.ProgressionMainPanel.transform;
                for (int i = 0; i < pt.childCount; i++)
                {
                    string childName = pt.GetChild(i).name;
                    panelChildNames.Add(childName);
                    if (childName == "AchievementDebugTestBanner")
                    {
                        suspicious.Add("ProgressionPanel 자식: AchievementDebugTestBanner");
                    }
                }
            }

            // 정확히 MilestoneNotificationHUD 루트만 제거 (씬은 저장하지 않음)
            foreach (GameObject toast in removedToasts)
            {
                UnityEngine.Object.DestroyImmediate(toast);
            }

            GameObject[] afterRoots = scene.GetRootGameObjects();
            int remainingToastCount = afterRoots.Count(r => r != null && r.name == "MilestoneNotificationHUD");
            report.AppendLine($"[제거 완료] MilestoneNotificationHUD 제거={removedToasts.Count}개, 잔여={remainingToastCount}개");
            report.AppendLine($"[정리 후 상태] isDirty={scene.isDirty}, 루트 수={afterRoots.Length} (씬 저장 안 함)");
            report.AppendLine($"[열린 씬 루트 목록] {string.Join(", ", afterRoots.Select(r => r.name))}");
            report.AppendLine($"[ProgressionPanel 자식 목록] {string.Join(", ", panelChildNames)}");
            report.AppendLine($"[기타 의심 잔여물(미삭제)] {(suspicious.Count == 0 ? "없음" : string.Join(", ", suspicious))}");

            File.WriteAllText(Output + "/cleanup-scene.txt", report.ToString(), Encoding.UTF8);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(target.GetType().Name, name);
            field.SetValue(target, value);
        }

        private static void InvokeMethod(object target, string name)
        {
            MethodInfo method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            method?.Invoke(target, null);
        }

        private static void Require(bool condition, string message, List<string> results)
        {
            if (!condition) throw new InvalidOperationException("검증 실패: " + message);
            results?.Add("PASS " + message);
        }
    }
}
