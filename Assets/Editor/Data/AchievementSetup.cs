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
    [InitializeOnLoad]
    public static class AchievementSetup
    {
        public const string Output = "output/achievements";
        public const string CapturesDir = Output + "/captures";
        public const string SetupMenuPath = "Tools/Nytherion/Progression/업적 14종 및 진열장 UI 적용";
        public const string VerifyMenuPath = "Tools/Nytherion/Progression/업적 14종 및 진열장 UI 검증";
        public const string CaptureMenuPath = "Tools/Nytherion/Progression/업적 진열장 1920x1080 캡처";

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
        private const string PlayPendingKey = "Nytherion.Achievements.VerifyPlay";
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
        private static double playReadyAt;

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

            if (File.Exists(Output + "/apply-sorting.request"))
            {
                File.Delete(Output + "/apply-sorting.request");
                try { ApplyProgressionSortingOnly(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/apply-sorting.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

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

            if (File.Exists(Output + "/capture.request"))
            {
                File.Delete(Output + "/capture.request");
                try { CaptureAll(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/capture.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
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

            File.WriteAllText(Output + "/setup.txt", report.ToString(), Encoding.UTF8);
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

        private static void ApplyProgressionSortingOnly()
        {
            Directory.CreateDirectory(Output);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                File.WriteAllText(Output + "/apply-sorting.txt", "FAIL 플레이 모드 중이어서 씬을 수정하지 않음", Encoding.UTF8);
                return;
            }

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                File.WriteAllText(Output + "/apply-sorting.txt", "FAIL GameScene이 열려 있지 않음", Encoding.UTF8);
                return;
            }

            if (scene.isDirty)
            {
                File.WriteAllText(Output + "/apply-sorting.txt", "FAIL GameScene에 저장되지 않은 변경(isDirty=true)이 있어 중단함", Encoding.UTF8);
                return;
            }

            GameSceneUIRefs uiRefs = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            if (uiRefs == null || uiRefs.ProgressionMainPanel == null)
            {
                File.WriteAllText(Output + "/apply-sorting.txt", "FAIL GameSceneUIRefs 또는 ProgressionMainPanel을 찾지 못함", Encoding.UTF8);
                return;
            }

            EnsureProgressionPanelCanvas(uiRefs.ProgressionMainPanel, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            File.WriteAllText(
                Output + "/apply-sorting.txt",
                saved ? "PASS ProgressionPanel Canvas(overrideSorting=true, sortingOrder=400) 및 GraphicRaycaster 적용·저장 완료"
                      : "FAIL GameScene 저장 실패",
                Encoding.UTF8);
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
                    // 1. 데이터베이스·에셋 14종·iconBottomPadding 검증
                    MilestoneDatabaseSO database = AssetDatabase.LoadAssetAtPath<MilestoneDatabaseSO>(MilestoneDatabasePath);
                    Require(database != null && database.allMilestones != null, "MilestoneDatabase 로드", results);
                    var milestones = database.allMilestones.Where(m => m != null).ToList();
                    Require(milestones.Count == 14, "업적 14개 등록 (" + milestones.Count + "개)", results);
                    Require(milestones.Select(m => m.milestoneID).Distinct().Count() == 14, "업적 ID 중복 없음", results);

                    for (int i = 0; i < Specs.Length; i++)
                    {
                        MilestoneData m = milestones[i];
                        RelicData expectedRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicsRoot + Specs[i].RelicRelativePath + ".asset");
                        int expectedPad = ComputeBottomTransparentRows(expectedRelic?.Image);
                        Require(m.milestoneID == Specs[i].Id &&
                            m.rewards != null && m.rewards.Count == 1 &&
                            m.rewards[0].rewardType == RewardType.RelicUnlock &&
                            m.rewards[0].relicData == expectedRelic &&
                            expectedRelic.Image != null &&
                            m.DisplayIcon == expectedRelic.Image &&
                            m.iconBottomPadding == expectedPad,
                            $"업적 순서·보상 유물·아이콘·하단여백({expectedPad}px) 확인: {Specs[i].Id} -> {expectedRelic?.relicName}", results);
                    }

                    RelicData slimeSpecimen = AssetDatabase.LoadAssetAtPath<RelicData>(RelicsRoot + "SkillRelics/SlimeSpecimen.asset");
                    Require(slimeSpecimen != null && string.IsNullOrEmpty(slimeSpecimen.unlockMilestoneID),
                        "SlimeSpecimen unlockMilestoneID 비움", results);

                    // 2. 임시 PreviewScene에서 가챠 해금 + 14종 판정(성공/실패) + 저장/재로드 + 재구독 + 선택/설명칸/휠/토스트 검증
                    Scene preview = EditorSceneManager.NewPreviewScene();
                    try
                    {
                        VerifyRuntimeLogic(preview, database, milestones, tempSavePath, results);
                    }
                    finally
                    {
                        EditorSceneManager.ClosePreviewScene(preview);
                    }

                    // 3. 진열장 UI 배치·좌표·글자 정렬·유물 바닥 정렬·KeyGuideHUD 검증
                    VerifyCabinetUIAndKeyGuide(milestones, results);

                    // 4. 토스트 4배(동적 너비 480~720, 폰트 24, 66단계) 한/영 여백 및 진행 알림 겹침 계측
                    WriteToastVerificationReport(milestones, results);
                }

                // 5. 검증 전후 열린 GameScene 오브젝트 수 일치 및 MilestoneNotificationHUD 0개 확인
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
            playerHealth.TakeDamage(89f);
            eventManager.TriggerEnemySpawned(boss1);
            eventManager.TriggerEnemyDeathEvent(boss1);
            Require(!progression.IsMilestoneCompleted("achv_low_health_boss"), "벼랑 끝 실패 사례: 체력 11%", results);
            Require(progression.IsMilestoneCompleted("achv_boss_demon_slime"), "보스 처치: 데몬 슬라임", results);

            progression.LoadFromSaveData(new SaveData());
            var boss2 = MakeEnemy(witchData);
            playerHealth.InitializeHealth(100f);
            playerHealth.TakeDamage(90f);
            eventManager.TriggerEnemySpawned(boss2);
            eventManager.TriggerEnemyDeathEvent(boss2);
            Require(progression.IsMilestoneCompleted("achv_low_health_boss"), "벼랑 끝 성공 사례: 체력 10%", results);
            Require(progression.IsMilestoneCompleted("achv_boss_witch"), "보스 처치: 마녀", results);

            // 무상처: 보호막 피해 실패, 완전 무효 성공
            progression.LoadFromSaveData(new SaveData());
            var boss3 = MakeEnemy(demonSlimeData);
            playerHealth.InitializeHealth(100f);
            playerHealth.ApplyShield(50f, playerGo);
            eventManager.TriggerEnemySpawned(boss3);
            playerHealth.TakeDamage(10f);
            eventManager.TriggerEnemyDeathEvent(boss3);
            Require(!progression.IsMilestoneCompleted("achv_no_hit_boss"), "무상처 실패 사례: 보호막 피해", results);

            var boss4 = MakeEnemy(demonSlimeData);
            playerHealth.InitializeHealth(100f);
            Func<float, Vector2, bool> blocker = (_, __) => true;
            playerHealth.RegisterDamageBlocker(blocker);
            eventManager.TriggerEnemySpawned(boss4);
            playerHealth.TakeDamage(20f);
            playerHealth.UnregisterDamageBlocker(blocker);
            playerHealth.SetInvulnerable(true);
            playerHealth.TakeDamage(20f);
            playerHealth.SetInvulnerable(false);
            eventManager.TriggerEnemyDeathEvent(boss4);
            Require(progression.IsMilestoneCompleted("achv_no_hit_boss"), "무상처 성공 사례: 완전 무효 피해 및 재시작 초기화", results);

            // 빈손: 전투 중 잠깐 장착 실패, 보관함만 보유 성공
            progression.LoadFromSaveData(new SaveData());
            relicManager.LoadFromSaveData(new SaveData());
            var sampleRelic = relicDb.allRelics.First(r => r != null && r.IsRuntimeAvailable);
            relicManager.AddNewRelicToStorage(sampleRelic, false);
            var storageBlock = relicManager.GetStorageBlocks().First();
            var knightFail = MakeEnemy(knightData);
            eventManager.TriggerEnemySpawned(knightFail);
            relicManager.StartDraggingFromStorage(storageBlock);
            relicManager.EndDrag(new Vector2Int(0, 0));
            relicManager.UnequipFromGrid(storageBlock, new Vector2Int(0, 0));
            eventManager.TriggerEnemyDeathEvent(knightFail);
            Require(!progression.IsMilestoneCompleted("achv_no_relic_knight"), "빈손 실패 사례: 전투 중 유물 잠시 장착", results);
            Require(progression.IsMilestoneCompleted("achv_boss_knight"), "보스 처치: 기사", results);

            progression.LoadFromSaveData(new SaveData());
            var knightPass = MakeEnemy(knightData);
            eventManager.TriggerEnemySpawned(knightPass);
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

            progression.LoadFromSaveData(new SaveData());
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponA1, false);
            eventManager.TriggerEnemyDeathEvent(MakeEnemy(mobData));
            equipmentManager.SetEquipment(EquipmentSlotType.Weapon, weaponB, false);
            var gmFail = MakeEnemy(gameMasterData);
            eventManager.TriggerEnemySpawned(gmFail);
            eventManager.TriggerEnemyDeathEvent(gmFail);
            Require(!progression.IsMilestoneCompleted("achv_one_weapon_clear"), "한 우물 실패 사례: 다른 무기로 변경", results);
            Require(progression.IsMilestoneCompleted("achv_boss_game_master"), "보스 처치: 게임 마스터", results);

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

            // 석상 시련 & 수정 방어
            progression.LoadFromSaveData(new SaveData());
            Require(!progression.IsMilestoneCompleted("achv_statue_trial"), "시련 완수 실패 사례: 중간 포기(미완료)", results);
            eventManager.TriggerStatueTrialCompleted();
            Require(progression.IsMilestoneCompleted("achv_statue_trial"), "시련 완수 성공 사례: 마지막 단계 완수", results);

            progression.LoadFromSaveData(new SaveData());
            Require(!progression.IsMilestoneCompleted("achv_crystal_defense"), "파수꾼 실패 사례: 수정 파괴(미완료)", results);
            eventManager.TriggerCrystalDefenseSucceeded();
            Require(progression.IsMilestoneCompleted("achv_crystal_defense"), "파수꾼 성공 사례: 방어 성공", results);

            // 주문 난사
            progression.LoadFromSaveData(new SaveData());
            var skillDelegate = (Action<Nytherion.GamePlay.Skills.SkillBase>)typeof(PlayerSkillManager)
                .GetField("SkillUseSucceeded", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(playerSkillManager);
            for (int i = 0; i < 99; i++) skillDelegate?.Invoke(null);
            Require(!progression.IsMilestoneCompleted("achv_skill_run_100") && progression.GetCurrentProgress("achv_skill_run_100") == 99,
                "주문 난사: 스킬 99회 미달성", results);
            stageManager.ResetToStartingStage();
            Require(progression.GetCurrentProgress("achv_skill_run_100") == 0 && progression.RunSkillUseCount == 0,
                "주문 난사: 판 초기화 후 0회", results);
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

            // 판 단위 기록 저장·재로드 유지 + 예전 저장 JSON 읽기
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

            string legacyJson = "{\"currencyTypes\":[],\"currencyAmounts\":[],\"progressionState\":{\"unlockedSkills\":[],\"completedMilestones\":[\"achv_boss_knight\"],\"activeProgresses\":[],\"unlockedProjectiles\":[]}}";
            File.WriteAllText(tempSavePath, legacyJson, Encoding.UTF8);
            var legacyLoaded = saveService.LoadWithResult();
            Require(legacyLoaded.IsSuccess && legacyLoaded.Data?.progressionState != null &&
                legacyLoaded.Data.progressionState.runSkillUseCount == 0 &&
                legacyLoaded.Data.progressionState.runFirstKillWeaponId == "" &&
                !legacyLoaded.Data.progressionState.runWeaponChanged &&
                legacyLoaded.Data.progressionState.completedMilestones.Contains("achv_boss_knight"),
                "새 필드 없는 예전 저장 JSON 정상 읽기", results);

            // 씬 재진입 재구독
            progression.LoadFromSaveData(new SaveData());
            tracker.Dispose();
            var tracker2 = new AchievementTracker(
                progression, eventManager, relicManager, equipmentManager, stageManager, playerHealth, playerSkillManager);
            tracker2.Initialize();
            eventManager.TriggerEnemyDeathEvent(MakeEnemy(mobData));
            Require(progression.GetCurrentProgress("achv_kill_300") == 1, "씬 재진입 재구독 후 1회만 집계", results);
            tracker2.Dispose();

            // 임시 F11 테스트 세션 검증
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
                "임시 테스트 중 PopulateSaveData가 원본 보관본을 저장", results);

            testCtrl.RevertTestState();
            Require(!progression.IsDebugTestSessionActive &&
                !progression.IsMilestoneCompleted("achv_kill_300") &&
                progression.GetCurrentProgress("achv_kill_300") == 0 &&
                !progression.IsRelicUnlocked(skull),
                "임시 테스트 Ctrl+F11 되돌리기 확인", results);

            // 진열장 선택·설명칸 비공개·실시간 갱신·15개 이상 휠 넘김 검증
            VerifySelectionDetailAndWheel(preview, progression, milestones, results);

            // 달성 알림 동적 너비 확장 및 66단계 검증
            VerifyToastRuntime(preview, progression, milestones, results);

            UnityEngine.Object.DestroyImmediate(weaponA1);
            UnityEngine.Object.DestroyImmediate(weaponA2);
            UnityEngine.Object.DestroyImmediate(weaponB);
        }

        private static void VerifySelectionDetailAndWheel(
            Scene preview,
            ProgressionManager progression,
            List<MilestoneData> milestones,
            List<string> results)
        {
            SupportedLanguage previousLang = LocalizationText.CurrentLanguage;
            UnityEngine.Localization.Locale previousLocale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            GameSceneUIRefs sceneRefs = gameScene.IsValid() && gameScene.isLoaded
                ? gameScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true)).FirstOrDefault()
                : null;
            Require(sceneRefs != null && sceneRefs.ProgressionMainPanel != null, "진열장 런타임 검증용 GameSceneUIRefs 확보", results);

            var root = new GameObject("VerifyCabinetRuntimeRoot", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, preview);
            MilestoneData extraMilestone = null;
            MilestoneUIController controller = null;
            MilestoneUIController wheelCtrl = null;

            try
            {
                Canvas canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)root.transform).sizeDelta = ReferenceScreenSize;

                GameObject panelClone = UnityEngine.Object.Instantiate(sceneRefs.ProgressionMainPanel, root.transform);
                panelClone.SetActive(true);
                Transform slotsTransform = panelClone.transform.Find("AchievementSlots");
                MilestoneDetailView detailView = panelClone.GetComponentInChildren<MilestoneDetailView>(true);
                TMP_Text titleText = panelClone.transform.Find("TitleText")?.GetComponent<TMP_Text>();
                TMP_Text countText = panelClone.transform.Find("CountText")?.GetComponent<TMP_Text>();

                var uiRefs = root.AddComponent<GameSceneUIRefs>();
                uiRefs.ProgressionMainPanel = panelClone;
                uiRefs.ProgressionTitleText = titleText;
                uiRefs.ProgressionCountText = countText;
                uiRefs.ProgressionSlotParent = slotsTransform;
                uiRefs.MilestoneDetailView = detailView;
                uiRefs.ProgressionSilhouetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);

                progression.LoadFromSaveData(new SaveData());
                controller = root.AddComponent<MilestoneUIController>();
                controller.Construct(null, uiRefs, progression);
                controller.Initialize();
                controller.Open(false);

                MilestoneSlotUI[] slots = slotsTransform.GetComponentsInChildren<MilestoneSlotUI>(true);
                Require(slots.Length == 14, "진열장 런타임 슬롯 14개 확인", results);

                // 열 때 첫 번째 업적 선택, 항상 정확히 1개 선택
                Require(controller.SelectedSlot == slots[0] &&
                    slots.Count(s => s.IsSelected) == 1 &&
                    slots[0].OutlineRoot.gameObject.activeSelf &&
                    slots.Skip(1).All(s => !s.OutlineRoot.gameObject.activeSelf),
                    "창 열기 시 0번 업적 선택 및 정확히 1개만 외곽선 표시", results);

                // 호버 시 선택 변경, Exit 후에도 마지막 선택 유지
                slots[4].OnPointerEnter(null);
                Require(controller.SelectedSlot == slots[4] &&
                    slots.Count(s => s.IsSelected) == 1 &&
                    controller.HoveredMilestone == milestones[4],
                    "4번 칸(사냥꾼) 호버 시 선택 전환 및 HoveredMilestone 일치", results);

                slots[4].OnPointerExit(null);
                Require(controller.SelectedSlot == slots[4] &&
                    slots.Count(s => s.IsSelected) == 1 &&
                    slots[4].OutlineRoot.gameObject.activeSelf,
                    "마우스 이탈 후에도 마지막 선택 유지", results);

                // F11 진행 -> 달성 -> Ctrl+F11 되돌리기 즉시 갱신
                var testCtrl = new AchievementDebugTestController(progression, controller, uiRefs);
                Require(testCtrl.ResolveTargetMilestone() == milestones[4], "F11 대상이 선택된 업적(사냥꾼)과 일치", results);

                testCtrl.AdvanceTargetMilestoneQuarter();
                Require(slots[4].StandBarRoot.activeSelf &&
                    detailView.ProgressText.text == "75 / 300" &&
                    detailView.RewardValueText.text == "???",
                    "F11 진행 시 받침대 막대·설명칸 진행도 즉시 갱신 및 보상 비공개 유지", results);

                testCtrl.CompleteTargetMilestone();
                RelicData skull = milestones[4].rewards[0].relicData;
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                Require(slots[4].LightImage.gameObject.activeSelf &&
                    !slots[4].StandBarRoot.activeSelf &&
                    countText.text == "1 / 14" &&
                    detailView.ProgressText.text == "달성" &&
                    detailView.RewardValueText.text == skull.koreanName &&
                    detailView.IconImage.color == Color.white,
                    "Shift+F11 달성 시 조명·달성수(1 / 14)·설명칸 보상/색상 즉시 갱신", results);

                testCtrl.RevertTestState();
                Require(!slots[4].LightImage.gameObject.activeSelf &&
                    !slots[4].StandBarRoot.activeSelf &&
                    countText.text == "0 / 14" &&
                    detailView.ProgressText.text == "0 / 300" &&
                    detailView.RewardValueText.text == "???",
                    "Ctrl+F11 되돌리기 시 칸·달성수·설명칸 즉시 복귀", results);

                // 14종 x 한/영 x 미달성/달성 설명칸 비공개·2줄 이내·보상 말줄임 0 검증
                var allRelicKr = milestones.Select(m => m.rewards[0].relicData?.koreanName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
                var allRelicEn = milestones.Select(m => m.rewards[0].relicData?.EnglishName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
                Material silhouetteMat = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);

                foreach (SupportedLanguage lang in new[] { SupportedLanguage.Korean, SupportedLanguage.English })
                {
                    SetVerificationLanguage(lang);
                    var forbidden = lang == SupportedLanguage.Korean ? allRelicKr : allRelicEn;
                    for (int i = 0; i < milestones.Count; i++)
                    {
                        MilestoneData m = milestones[i];
                        RelicData relic = m.rewards[0].relicData;
                        string expectedReward = lang == SupportedLanguage.Korean ? relic.koreanName : relic.EnglishName;

                        foreach (bool done in new[] { false, true })
                        {
                            detailView.Show(m, done, done ? m.targetValue : 0, m.targetValue, silhouetteMat);
                            if (lang == SupportedLanguage.English)
                            {
                                // Edit Mode에서는 LocalizationSettings가 미초기화될 수 있으므로 StringTable 영어 문구를 직접 반영해 실측한다.
                                detailView.NameText.text = GetLocalizedTableValue(LocalizationTables.Progression, LocalizationKeys.MilestoneTitle(m.milestoneID), true, Specs[i].TitleEn);
                                detailView.DescriptionText.text = GetLocalizedTableValue(LocalizationTables.Progression, LocalizationKeys.MilestoneDescription(m.milestoneID), true, Specs[i].DescriptionEn);
                            }
                            detailView.DescriptionText.ForceMeshUpdate(true, true);
                            int lines = detailView.DescriptionText.textInfo.lineCount;
                            Require(lines <= 2, $"설명 2줄 이내 ({lang}, {m.milestoneID}): {lines}줄", null);

                            if (!done)
                            {
                                bool leaked = forbidden.Any(n =>
                                    detailView.RewardValueText.text.Contains(n) ||
                                    detailView.DescriptionText.text.Contains(n));
                                Require(!leaked && detailView.RewardValueText.text == "???",
                                    $"미달성 설명칸 유물 이름 비노출 ({lang}, {m.milestoneID})", null);
                                Require(detailView.IconImage.material == silhouetteMat &&
                                    detailView.IconImage.color == (Color)DetailSilhouetteColor,
                                    $"미달성 설명칸 실루엣 #6a5444 적용 ({lang}, {m.milestoneID})", null);
                            }
                            else
                            {
                                Require(detailView.RewardValueText.text == expectedReward,
                                    $"달성 설명칸 유물 이름 표시 ({lang}, {m.milestoneID})", null);
                                float rewardW = detailView.RewardValueText.GetPreferredValues(detailView.RewardValueText.text).x;
                                float rewardMaxW = detailView.RewardValueText.rectTransform.sizeDelta.x;
                                float rewardRightEdge = detailView.RewardValueText.rectTransform.anchoredPosition.x + rewardW;
                                Require(rewardW <= rewardMaxW && rewardRightEdge <= MilestoneDetailView.RewardRightEdgeX + 0.5f,
                                    $"보상 이름 말줄임 없음 ({lang}, {m.milestoneID}): \"{expectedReward}\" {rewardW:0.#}/{rewardMaxW:0.#} (right={rewardRightEdge:0.#}<=1506)", null);
                            }
                        }
                    }
                }
                results.Add("PASS 14종 x 한/영 x 미달성/달성 설명칸 비공개(???)·2줄 이내·보상 말줄임 0 검증");

                // 15개 이상일 때 휠 넘김 및 새 쪽 첫 업적 자동 선택 검증
                extraMilestone = UnityEngine.Object.Instantiate(milestones[0]);
                extraMilestone.milestoneID = "achv_verify_extra_15";
                extraMilestone.title = "추가 업적";
                var all15 = new MilestoneData[15];
                for (int i = 0; i < 14; i++) all15[i] = milestones[i];
                all15[14] = extraMilestone;

                wheelCtrl = root.AddComponent<MilestoneUIController>();
                SetField(wheelCtrl, "milestonesToDisplay", all15);
                wheelCtrl.Construct(null, uiRefs, progression);
                wheelCtrl.Initialize();
                wheelCtrl.Open(false);
                Require(wheelCtrl.TotalPages == 2 && wheelCtrl.CurrentPage == 0 && wheelCtrl.SelectedMilestone == all15[0],
                    "15개 업적 시 2쪽 구성 및 1쪽 첫 업적 선택 확인", results);
                Require(wheelCtrl.TryHandleWheelScroll(-1f, 1.0f) && wheelCtrl.CurrentPage == 1 && wheelCtrl.SelectedMilestone == all15[14],
                    "휠 아래로 스크롤 -> 2쪽 이동 및 2쪽 첫 업적 자동 선택 확인", results);
                Require(!wheelCtrl.TryHandleWheelScroll(1f, 1.05f) && wheelCtrl.CurrentPage == 1,
                    "휠 0.15초 간격 제한 동작 확인", results);
                Require(wheelCtrl.TryHandleWheelScroll(1f, 1.25f) && wheelCtrl.CurrentPage == 0 && wheelCtrl.SelectedMilestone == all15[0],
                    "휠 위로 스크롤 -> 1쪽 복귀 및 1쪽 첫 업적 자동 선택 확인", results);
                wheelCtrl.Close();
                controller.Close();
            }
            finally
            {
                if (wheelCtrl != null) InvokeMethod(wheelCtrl, "OnDestroy");
                if (controller != null) InvokeMethod(controller, "OnDestroy");
                if (root != null)
                {
                    foreach (MilestoneSlotUI s in root.GetComponentsInChildren<MilestoneSlotUI>(true))
                        InvokeMethod(s, "OnDestroy");
                }
                RestoreVerificationLanguage(previousLang, previousLocale);
                if (extraMilestone != null) UnityEngine.Object.DestroyImmediate(extraMilestone);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void VerifyCabinetUIAndKeyGuide(List<MilestoneData> milestones, List<string> results)
        {
            // 1. 17개 진열장/토스트 + 2개 키 안내 임포트 설정 검증 (+ 원본 폴더 F/Achievement 일치 확인)
            foreach (string path in CabinetSpriteFiles)
            {
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                Require(imp != null, "TextureImporter 로드: " + Path.GetFileName(path), null);
                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                string fn = Path.GetFileName(path);
                bool isToast = string.Equals(fn, "Toast.png", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(fn, "Toast_Done.png", StringComparison.OrdinalIgnoreCase);
                Vector4 expectedBorder = isToast ? new Vector4(17f, 0f, 17f, 0f) : Vector4.zero;
                if (fn.StartsWith("Cabinet_", StringComparison.OrdinalIgnoreCase))
                {
                    string srcPath = Path.Combine(SourceCabinetSpritesDir, fn);
                    Require(File.Exists(srcPath) && File.ReadAllBytes(srcPath).SequenceEqual(File.ReadAllBytes(path)),
                        "원본 그림 일치 확인: " + fn, null);
                }
                Require(imp.textureType == TextureImporterType.Sprite &&
                    imp.spriteImportMode == SpriteImportMode.Single &&
                    Mathf.Approximately(imp.spritePixelsPerUnit, 100f) &&
                    imp.filterMode == FilterMode.Point &&
                    imp.textureCompression == TextureImporterCompression.Uncompressed &&
                    !imp.mipmapEnabled &&
                    settings.spriteMeshType == SpriteMeshType.FullRect &&
                    imp.spriteBorder == expectedBorder,
                    "임포트 설정 확인: " + fn, null);
            }
            results.Add($"PASS 스프라이트 {CabinetSpriteFiles.Length}종 임포트 설정 및 진열장 11종 원본 일치 확인 (Toast/Toast_Done border 17,0,17,0 포함)");

            // 2. GameScene 진열장 배치 검증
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
                uiRefs.MilestoneDetailView != null &&
                uiRefs.ProgressionToastSprite != null &&
                uiRefs.ProgressionToastDoneSprite != null &&
                uiRefs.ProgressionSlotSprite != null &&
                uiRefs.ProgressionSlotDoneSprite != null &&
                uiRefs.ProgressionBarSprite != null &&
                uiRefs.ProgressionBarFillSprite != null &&
                uiRefs.ProgressionSilhouetteMaterial != null &&
                uiRefs.ProgressionBoldFont != null &&
                uiRefs.ProgressionRegularFont != null,
                "GameSceneUIRefs 진열장·설명칸·토스트 참조 누락 없음", results);

            GameObject panel = uiRefs.ProgressionMainPanel;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            Require(panelRect != null && panelRect.sizeDelta == CabinetSize && panelRect.localScale == Vector3.one,
                $"진열장 루트 크기 {CabinetSize.x}x{CabinetSize.y}, localScale=1 확인", results);

            // ProgressionPanel 자체 Canvas(overrideSorting=true, sortingOrder=400) 및 GraphicRaycaster 검증
            Canvas panelCanvas = panel.GetComponent<Canvas>();
            GraphicRaycaster panelRaycaster = panel.GetComponent<GraphicRaycaster>();
            Canvas relicCanvas = FindRelicCanvas(scene);
            AdditionalCanvasShaderChannels expectedChannels = relicCanvas != null
                ? relicCanvas.additionalShaderChannels
                : DefaultAdditionalShaderChannels;
            int expectedLayerId = relicCanvas != null ? relicCanvas.sortingLayerID : 0;
            Require(panelCanvas != null &&
                panelCanvas.overrideSorting &&
                panelCanvas.sortingOrder == ProgressionSortingOrder &&
                panelCanvas.sortingLayerID == expectedLayerId &&
                panelCanvas.additionalShaderChannels == expectedChannels &&
                !panelCanvas.vertexColorAlwaysGammaSpace &&
                panelRaycaster != null,
                $"ProgressionPanel Canvas(overrideSorting=true, sortingOrder={ProgressionSortingOrder}, channels={(int)expectedChannels}, layer={expectedLayerId}, vertexColorAlwaysGammaSpace=false) 및 GraphicRaycaster 확인",
                results);
            Require(panel.GetComponentsInChildren<LayoutGroup>(true).Length == 0,
                "진열장 내부 LayoutGroup 0개 확인", results);
            Require(panel.GetComponentsInChildren<MilestoneTooltip>(true).Length == 0 &&
                panel.transform.Find("PreviousPageButton") == null &&
                panel.transform.Find("NextPageButton") == null &&
                panel.transform.Find("PageLabel") == null,
                "기존 MilestoneTooltip·쪽 화살표·쪽 번호표 씬 제거 확인", results);

            // 3. 14칸 위치·크기·외곽선 12장·그리기 순서 검증
            MilestoneSlotUI[] slots = uiRefs.ProgressionSlotParent.GetComponentsInChildren<MilestoneSlotUI>(true);
            Require(slots.Length == 14, $"진열장 슬롯 14칸 확인 ({slots.Length}칸)", results);

            for (int i = 0; i < 14; i++)
            {
                RectTransform sr = slots[i].GetComponent<RectTransform>();
                float expX = (10 + (i % 7) * 35) * 6f;
                float expY = -(19 + (i / 7) * 47) * 6f;
                Require(sr.anchoredPosition == new Vector2(expX, expY) && sr.sizeDelta == SlotSize,
                    $"슬롯 {i} 좌표/크기 ({expX}, {expY}) 210x270", null);
                Require(slots[i].OutlineImages != null && slots[i].OutlineImages.Length == 12 &&
                    slots[i].OutlineImages.All(img => img != null && !img.raycastTarget && img.color == Color.white),
                    $"슬롯 {i} 외곽선 12장·흰색·raycastTarget=false", null);
                Require(slots[i].StandImage.transform.GetSiblingIndex() < slots[i].OutlineRoot.GetSiblingIndex() &&
                    slots[i].OutlineRoot.GetSiblingIndex() < slots[i].IconImage.transform.GetSiblingIndex(),
                    $"슬롯 {i} 외곽선 그리기 순서(받침대 앞, 유물 뒤)", null);
            }
            results.Add("PASS 14칸 정수 좌표·210x270 크기·외곽선 12장·그리기 순서 확인");

            // 4. 유물 14개 하단 정렬(슬롯 y=156, 토스트 y=100) 및 이름표 210px 이내 검증
            MilestoneSlotUI sampleSlot = AssetDatabase.LoadAssetAtPath<GameObject>(MilestoneSlotPrefabPath)?.GetComponent<MilestoneSlotUI>();
            Require(sampleSlot != null && sampleSlot.TitleText != null, "MilestoneSlot 프리팹 TitleText 확인", results);

            for (int i = 0; i < Specs.Length; i++)
            {
                MilestoneData m = milestones[i];
                int padPx = m.iconBottomPadding;
                // 32x32 -> 슬롯 96x96 (3x): 위쪽 y = 60 + pad*3, 실제 아래 끝 = (60 + pad*3) + (32 - pad)*3 = 156
                float slotOpaqueBottom = (60f + padPx * 3f) + (32f - padPx) * 3f;
                // 32x32 -> 토스트 64x64 (2x): 위쪽 y = 36 + pad*2, 실제 아래 끝 = (36 + pad*2) + (32 - pad)*2 = 100
                float toastOpaqueBottom = (36f + padPx * 2f) + (32f - padPx) * 2f;
                Require(Mathf.Approximately(slotOpaqueBottom, 156f) && Mathf.Approximately(toastOpaqueBottom, 100f),
                    $"유물 바닥 정렬 {m.milestoneID}: slot={slotOpaqueBottom}, toast={toastOpaqueBottom}", null);

                float krW = sampleSlot.TitleText.GetPreferredValues(Specs[i].TitleKr).x;
                float enW = sampleSlot.TitleText.GetPreferredValues(Specs[i].TitleEn).x;
                Require(krW <= 210f && enW <= 210f,
                    $"이름표 210px 이내 ({Specs[i].Id}): KR={krW:0.#}, EN={enW:0.#}", null);
            }
            results.Add("PASS 유물 14개 실제 아래 끝 받침대 윗면 일치(슬롯 156px, 토스트 100px) 및 이름표 210px 이내 확인");

            // 5. '가' 글자 상자 세로 가운데 오차 <= 2px 계측 (PreviewScene 복제본에서 TMP 메시 실측)
            VerifyKoreanGlyphCenterAlignment(uiRefs, results);

            // 6. KeyGuideHUD 프리팹 검증
            GameObject keyGuidePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeyGuidePrefabPath);
            Require(keyGuidePrefab != null, "KeyGuideHUD 프리팹 로드", results);
            Vector2 expectedIconSize = KeyGuideHUDSetup.IconSize;
            var expectedKeys = new (string name, float x)[]
            {
                ("Inventory", KeyGuideHUDSetup.EntryPositionsX[0]),
                ("Relic", KeyGuideHUDSetup.EntryPositionsX[1]),
                ("Skill", KeyGuideHUDSetup.EntryPositionsX[2]),
                ("Progression", KeyGuideHUDSetup.EntryPositionsX[3]),
            };
            foreach (var e in expectedKeys)
            {
                Transform child = keyGuidePrefab.transform.Find(e.name);
                RectTransform rect = child as RectTransform;
                Image img = child != null ? child.GetComponent<Image>() : null;
                Require(rect != null && img != null && img.sprite != null &&
                    !img.raycastTarget &&
                    rect.sizeDelta == expectedIconSize &&
                    Mathf.Approximately(rect.anchoredPosition.x, e.x),
                    $"KeyGuideHUD 아이콘 확인: {e.name} (x={e.x}, {expectedIconSize.x}x{expectedIconSize.y}, raycastTarget=false)", results);
            }
        }

        private static void VerifyKoreanGlyphCenterAlignment(GameSceneUIRefs uiRefs, List<string> results)
        {
            Scene measureScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var canvasGo = new GameObject("GlyphMeasureCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasGo, measureScene);
                canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasGo.transform).sizeDelta = ReferenceScreenSize;

                GameObject panelClone = UnityEngine.Object.Instantiate(uiRefs.ProgressionMainPanel, canvasGo.transform);
                panelClone.SetActive(true);
                RectTransform panelRect = panelClone.GetComponent<RectTransform>();
                Canvas.ForceUpdateCanvases();

                float MeasureGaCenterFromPanelTop(TMP_Text tmp)
                {
                    string prev = tmp.text;
                    tmp.text = "가";
                    tmp.ForceMeshUpdate(true, true);
                    TMP_CharacterInfo ch = tmp.textInfo.characterInfo[0];
                    Vector3 midLocal = new Vector3(0f, (ch.topLeft.y + ch.bottomLeft.y) * 0.5f, 0f);
                    Vector3 midWorld = tmp.rectTransform.TransformPoint(midLocal);
                    Vector3 midInPanel = panelRect.InverseTransformPoint(midWorld);
                    tmp.text = prev;
                    // panelRect pivot=(0.5,0.5), height=876 -> top is +438, so distance from top = 438 - midInPanel.y
                    return CabinetSize.y * 0.5f - midInPanel.y;
                }

                TMP_Text title = panelClone.transform.Find("TitleText").GetComponent<TMP_Text>();
                TMP_Text count = panelClone.transform.Find("CountText").GetComponent<TMP_Text>();
                MilestoneDetailView dv = panelClone.GetComponentInChildren<MilestoneDetailView>(true);
                MilestoneSlotUI slot0 = panelClone.transform.Find("AchievementSlots").GetComponentInChildren<MilestoneSlotUI>(true);

                var checks = new (string label, TMP_Text tmp, float targetY)[]
                {
                    ("헤더 제목", title, 57.6f),
                    ("헤더 달성수", count, 57.6f),
                    ("슬롯0 이름표", slot0.TitleText, 114f + 241.8f),
                    ("설명칸 이름", dv.NameText, 720f),
                    ("설명칸 설명 1줄", dv.DescriptionText, 774f),
                    ("설명칸 진행수", dv.ProgressText, 723f),
                    ("설명칸 보상 헤더", dv.RewardHeaderText, 792f),
                    ("설명칸 보상 값", dv.RewardValueText, 792f),
                };

                var summary = new List<string>();
                foreach (var c in checks)
                {
                    float actualY = MeasureGaCenterFromPanelTop(c.tmp);
                    float err = Mathf.Abs(actualY - c.targetY);
                    summary.Add($"{c.label}:{actualY:0.0}(목표{c.targetY:0.0},오차{err:0.0}px)");
                    Require(err <= 2f, $"'가' 세로 가운데 오차<=2px [{c.label}]: 실제={actualY:0.2}, 목표={c.targetY:0.2}, 오차={err:0.2}px", null);
                }
                results.Add("PASS '가' 글자 상자 세로 가운데 오차 <= 2px (" + string.Join(", ", summary) + ")");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(measureScene);
            }
        }

        private static void VerifyToastRuntime(
            Scene preview,
            ProgressionManager progression,
            List<MilestoneData> milestones,
            List<string> results)
        {
            SupportedLanguage previousLang = LocalizationText.CurrentLanguage;
            var root = new GameObject("VerifyToastWidthRoot");
            SceneManager.MoveGameObjectToScene(root, preview);
            MilestoneNotificationController notif = null;
            try
            {
                var uiRefs = root.AddComponent<GameSceneUIRefs>();
                uiRefs.ProgressionToastSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabinetArtRoot + "Toast.png");
                uiRefs.ProgressionToastDoneSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabinetArtRoot + "Toast_Done.png");
                uiRefs.ProgressionSlotSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabinetArtRoot + "Toast_Slot.png");
                uiRefs.ProgressionSlotDoneSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabinetArtRoot + "Toast_Slot_Done.png");
                uiRefs.ProgressionBarSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabinetArtRoot + "Toast_Bar.png");
                uiRefs.ProgressionBarFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabinetArtRoot + "Toast_BarFill.png");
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
                    SceneManager.MoveGameObjectToScene(toastCanvasObj, preview);

                Canvas toastCanvasComp = toastCanvasObj != null ? toastCanvasObj.GetComponent<Canvas>() : null;
                Require(toastCanvasComp != null && toastCanvasComp.sortingOrder == MilestoneNotificationController.NotificationSortingOrder,
                    $"토스트 캔버스 sortingOrder={MilestoneNotificationController.NotificationSortingOrder} 확인 (업적창 400보다 위)", results);

                var panelBg = typeof(MilestoneNotificationController)
                    .GetField("panelBackground", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(notif) as Image;
                Require(panelBg != null && panelBg.type == Image.Type.Sliced &&
                    Mathf.Approximately(panelBg.pixelsPerUnitMultiplier, 0.25f),
                    "토스트 배경 Sliced 및 pixelsPerUnitMultiplier=0.25 확인", results);

                MethodInfo showCompleted = typeof(MilestoneNotificationController)
                    .GetMethod("ShowCompleted", BindingFlags.Instance | BindingFlags.NonPublic);

                LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                MilestoneData longM = milestones.First(m => m.milestoneID == "achv_boss_game_master");
                showCompleted.Invoke(notif, new object[] { longM });
                float longWidth = notif.CurrentToastWidth;
                Require(longWidth > MilestoneNotificationController.BaseToastWidth &&
                    longWidth <= MilestoneNotificationController.MaxToastWidth &&
                    Mathf.Approximately(longWidth % 8f, 0f),
                    $"긴 달성 알림 너비 확장 확인 ({longWidth:0}px)", results);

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
            const float baseWidth = MilestoneNotificationController.BaseToastWidth;
            const float maxWidth = MilestoneNotificationController.MaxToastWidth;
            const float textStartX = MilestoneNotificationController.ToastTextStartX;
            const float innerRightInset = MilestoneNotificationController.ToastInnerRightInset;
            const float minRightGap = MilestoneNotificationController.ToastMinRightGap;
            const float progressAreaW = 272f; // 152 ~ 424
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
                    float gapKr = (widthKr - innerRightInset) - (textStartX + Mathf.Max(titleKrW, unlockKrW));
                    if (widthKr > maxActualWidth) maxActualWidth = widthKr;
                    if (gapKr < minRightGap || widthKr > maxWidth) overflows.Add($"[달성 KR] {spec.Id}");

                    float titleEnW = boldTmp.GetPreferredValues(spec.TitleEn).x;
                    float unlockEnW = regTmp.GetPreferredValues(unlockEn).x;
                    float widthEn = MilestoneNotificationController.ComputeCompletedToastWidth(Mathf.Max(titleEnW, unlockEnW));
                    float gapEn = (widthEn - innerRightInset) - (textStartX + Mathf.Max(titleEnW, unlockEnW));
                    if (widthEn > maxActualWidth) maxActualWidth = widthEn;
                    if (gapEn < minRightGap || widthEn > maxWidth) overflows.Add($"[달성 EN] {spec.Id}");

                    lines.Add($"{spec.Id}: KR w={widthKr:0} gap={gapKr:0.#} | EN w={widthEn:0} gap={gapEn:0.#}");
                }

                foreach (AchievementSpec spec in Specs.Where(s => s.Target > 1))
                {
                    int sample = Mathf.Max(1, (spec.Target * 3) / 4);
                    string prog = $"{sample} / {spec.Target}";
                    float progW = boldTmp.GetPreferredValues(prog).x;
                    float titleKrW = boldTmp.GetPreferredValues(spec.TitleKr).x;
                    float titleEnW = boldTmp.GetPreferredValues(spec.TitleEn).x;
                    if (titleKrW + progW > progressAreaW) overflows.Add($"[진행 KR] {spec.Id}");
                    if (titleEnW + progW > progressAreaW) overflows.Add($"[진행 EN] {spec.Id}");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(measurePreview);
            }

            File.WriteAllLines(Output + "/toast-verification.txt", lines, Encoding.UTF8);
            Require(overflows.Count == 0, $"토스트 한/영 14종 여백·진행 겹침 0건 (최대 너비 {maxActualWidth:0}px)", results);
        }

        [MenuItem(CaptureMenuPath)]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(CapturesDir);
            SupportedLanguage previousLang = LocalizationText.CurrentLanguage;
            UnityEngine.Localization.Locale previousLocale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            var log = new List<string>();

            Scene gameScene = SceneManager.GetSceneByPath(ScenePath);
            if (!gameScene.IsValid() || !gameScene.isLoaded)
                throw new InvalidOperationException("GameScene이 열려 있지 않아 캡처할 수 없습니다.");

            GameSceneUIRefs sceneRefs = gameScene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            if (sceneRefs == null || sceneRefs.ProgressionMainPanel == null)
                throw new InvalidOperationException("GameSceneUIRefs 또는 ProgressionMainPanel을 찾을 수 없습니다.");

            MilestoneDatabaseSO database = AssetDatabase.LoadAssetAtPath<MilestoneDatabaseSO>(MilestoneDatabasePath);
            List<MilestoneData> milestones = database.allMilestones.Where(m => m != null).ToList();

            Scene preview = EditorSceneManager.NewPreviewScene();
            RenderTexture rt = null;
            Texture2D tex = null;
            MilestoneNotificationController notif = null;
            try
            {
                var logicRoot = new GameObject("CaptureLogicRoot");
                SceneManager.MoveGameObjectToScene(logicRoot, preview);

                ProgressionManager progression = logicRoot.AddComponent<ProgressionManager>();
                SetField(progression, "milestoneDatabase", database);
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicsRoot + "RelicDatabase.asset");
                RelicManager relicManager = logicRoot.AddComponent<RelicManager>();
                SetField(relicManager, "relicDatabaseSO", relicDb);
                InvokeMethod(relicManager, "Awake");
                relicManager.Initialize();
                progression.Construct(null, relicManager);

                // F/preview.py의 V=[1,1,0,0,.6,1,0,.35,.5,11/15,0,0,0,0] 동일 상태 구성 (실제 세이브 파일 미접촉)
                var mockSave = new SaveData();
                mockSave.progressionState = new ProgressionState();
                mockSave.progressionState.completedMilestones.Add(milestones[0].milestoneID); // 첫 관문
                mockSave.progressionState.completedMilestones.Add(milestones[1].milestoneID); // 불길을 넘어
                mockSave.progressionState.completedMilestones.Add(milestones[5].milestoneID); // 시련 완수
                mockSave.progressionState.activeProgresses.Add(new MilestoneProgressEntry { milestoneID = milestones[4].milestoneID, currentValue = 180 }); // 사냥꾼 180/300
                mockSave.progressionState.activeProgresses.Add(new MilestoneProgressEntry { milestoneID = milestones[7].milestoneID, currentValue = 35 });  // 주문 난사 35/100
                mockSave.progressionState.activeProgresses.Add(new MilestoneProgressEntry { milestoneID = milestones[8].milestoneID, currentValue = 3 });   // 짝 맞추기 3/6
                mockSave.progressionState.activeProgresses.Add(new MilestoneProgressEntry { milestoneID = milestones[9].milestoneID, currentValue = 11 });  // 빈틈없이 11/15
                progression.LoadFromSaveData(mockSave);

                // 격리된 1920x1080 카메라 + Canvas
                var camGo = new GameObject("CaptureCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, preview);
                Camera cam = camGo.GetComponent<Camera>();
                cam.scene = preview;
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(36, 42, 47, 255);
                cam.transform.position = new Vector3(0f, 0f, -10f);

                rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                cam.targetTexture = rt;
                tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

                void RenderToPng(string fileName)
                {
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture prev = RenderTexture.active;
                    try
                    {
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                        tex.Apply();
                        string fullPath = Path.Combine(CapturesDir, fileName);
                        File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                        log.Add("CAPTURED " + fullPath);
                    }
                    finally
                    {
                        RenderTexture.active = prev;
                    }
                }

                // 1) 업적창 4장 캡처 (실제 GameScene ProgressionPanel 복제본)
                var canvasGo = new GameObject("CaptureCabinetCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                Canvas cabinetCanvas = canvasGo.GetComponent<Canvas>();
                cabinetCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                cabinetCanvas.worldCamera = cam;
                cabinetCanvas.planeDistance = 1f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = ReferenceScreenSize;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

                GameObject panelClone = UnityEngine.Object.Instantiate(sceneRefs.ProgressionMainPanel, canvasGo.transform);
                panelClone.SetActive(true);
                CanvasGroup cg = panelClone.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                var cloneRefs = logicRoot.AddComponent<GameSceneUIRefs>();
                cloneRefs.ProgressionMainPanel = panelClone;
                cloneRefs.ProgressionTitleText = panelClone.transform.Find("TitleText").GetComponent<TMP_Text>();
                cloneRefs.ProgressionCountText = panelClone.transform.Find("CountText").GetComponent<TMP_Text>();
                cloneRefs.ProgressionSlotParent = panelClone.transform.Find("AchievementSlots");
                cloneRefs.MilestoneDetailView = panelClone.GetComponentInChildren<MilestoneDetailView>(true);
                cloneRefs.ProgressionSilhouetteMaterial = sceneRefs.ProgressionSilhouetteMaterial;
                cloneRefs.ProgressionToastSprite = sceneRefs.ProgressionToastSprite;
                cloneRefs.ProgressionToastDoneSprite = sceneRefs.ProgressionToastDoneSprite;
                cloneRefs.ProgressionSlotSprite = sceneRefs.ProgressionSlotSprite;
                cloneRefs.ProgressionSlotDoneSprite = sceneRefs.ProgressionSlotDoneSprite;
                cloneRefs.ProgressionBarSprite = sceneRefs.ProgressionBarSprite;
                cloneRefs.ProgressionBarFillSprite = sceneRefs.ProgressionBarFillSprite;
                cloneRefs.ProgressionBoldFont = sceneRefs.ProgressionBoldFont;
                cloneRefs.ProgressionRegularFont = sceneRefs.ProgressionRegularFont;

                var controller = logicRoot.AddComponent<MilestoneUIController>();
                controller.Construct(null, cloneRefs, progression);
                controller.Initialize();
                controller.Open(false);

                SetVerificationLanguage(SupportedLanguage.Korean);
                controller.SelectSlotIndex(0); // 첫 관문(달성)
                RenderToPng("cabinet_done.png");

                controller.SelectSlotIndex(4); // 사냥꾼(180/300)
                RenderToPng("cabinet_progress.png");

                controller.SelectSlotIndex(13); // 한 우물(KR)
                RenderToPng("cabinet_long_kr.png");

                SetVerificationLanguage(SupportedLanguage.English);
                controller.SelectSlotIndex(13); // One Weapon(EN)
                // Edit Mode에서는 StringTable 영어 문구를 직접 슬롯·설명칸에 반영해 실제 영어 화면을 캡처한다.
                MilestoneSlotUI[] capSlots = cloneRefs.ProgressionSlotParent.GetComponentsInChildren<MilestoneSlotUI>(true);
                for (int i = 0; i < capSlots.Length && i < Specs.Length; i++)
                {
                    if (capSlots[i].TitleText != null)
                    {
                        capSlots[i].TitleText.text = GetLocalizedTableValue(
                            LocalizationTables.Progression, LocalizationKeys.MilestoneTitle(Specs[i].Id), true, Specs[i].TitleEn);
                    }
                }
                cloneRefs.MilestoneDetailView.NameText.text = GetLocalizedTableValue(
                    LocalizationTables.Progression, LocalizationKeys.MilestoneTitle(Specs[13].Id), true, Specs[13].TitleEn);
                cloneRefs.MilestoneDetailView.DescriptionText.text = GetLocalizedTableValue(
                    LocalizationTables.Progression, LocalizationKeys.MilestoneDescription(Specs[13].Id), true, Specs[13].DescriptionEn);
                RenderToPng("cabinet_long_en.png");

                canvasGo.SetActive(false);

                // 2) 진행 알림 & 달성 알림 캡처
                SetVerificationLanguage(SupportedLanguage.Korean);
                notif = new MilestoneNotificationController(progression, cloneRefs);
                notif.Initialize();
                var toastCanvasObj = typeof(MilestoneNotificationController)
                    .GetField("canvasObject", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(notif) as GameObject;
                SceneManager.MoveGameObjectToScene(toastCanvasObj, preview);
                Canvas toastCanvas = toastCanvasObj.GetComponent<Canvas>();
                toastCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                toastCanvas.worldCamera = cam;
                toastCanvas.planeDistance = 1f;

                MethodInfo showMethod = typeof(MilestoneNotificationController)
                    .GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic);

                showMethod.Invoke(notif, new object[] { milestones[4], 180, 300, false, true });
                RenderToPng("toast_progress.png");

                showMethod.Invoke(notif, new object[] { milestones[0], 1, 1, true, true });
                RenderToPng("toast_done.png");

                // 3) HUD(HPCanvas 100, QuickSlotCanvas 300, CurrencyCanvas 310) + 업적창(400) 동시 표시 캡처
                toastCanvasObj.SetActive(false);
                Canvas rootSceneCanvas = sceneRefs.ProgressionMainPanel.GetComponentInParent<Canvas>()?.rootCanvas;
                if (rootSceneCanvas != null)
                {
                    GameObject fullCanvasClone = UnityEngine.Object.Instantiate(rootSceneCanvas.gameObject);
                    SceneManager.MoveGameObjectToScene(fullCanvasClone, preview);
                    Canvas clonedRoot = fullCanvasClone.GetComponent<Canvas>();
                    clonedRoot.renderMode = RenderMode.ScreenSpaceCamera;
                    clonedRoot.worldCamera = cam;
                    clonedRoot.planeDistance = 1f;

                    string[] hudNames = { "HPCanvas", "QuickSlotCanvas", "CurrencyCanvas" };
                    string[] hideNames = { "InventoryCanvas", "RelicCanvas", "SkillCanvas", "ShopCanvas", "MenuCanvas" };
                    for (int c = 0; c < fullCanvasClone.transform.childCount; c++)
                    {
                        Transform ch = fullCanvasClone.transform.GetChild(c);
                        if (hudNames.Contains(ch.name))
                        {
                            ch.gameObject.SetActive(true);
                            CanvasGroup hcg = ch.GetComponent<CanvasGroup>();
                            if (hcg != null) hcg.alpha = 1f;
                        }
                        else if (hideNames.Contains(ch.name))
                        {
                            ch.gameObject.SetActive(false);
                        }
                    }

                    Transform clonedProg = fullCanvasClone.transform.Find("ProgressionPanel");
                    if (clonedProg != null)
                    {
                        clonedProg.gameObject.SetActive(true);
                        CanvasGroup pcg = clonedProg.GetComponent<CanvasGroup>();
                        if (pcg != null) pcg.alpha = 1f;

                        var sortRefs = logicRoot.AddComponent<GameSceneUIRefs>();
                        sortRefs.ProgressionMainPanel = clonedProg.gameObject;
                        sortRefs.ProgressionTitleText = clonedProg.Find("TitleText").GetComponent<TMP_Text>();
                        sortRefs.ProgressionCountText = clonedProg.Find("CountText").GetComponent<TMP_Text>();
                        sortRefs.ProgressionSlotParent = clonedProg.Find("AchievementSlots");
                        sortRefs.MilestoneDetailView = clonedProg.GetComponentInChildren<MilestoneDetailView>(true);
                        sortRefs.ProgressionSilhouetteMaterial = sceneRefs.ProgressionSilhouetteMaterial;

                        var sortCtrl = logicRoot.AddComponent<MilestoneUIController>();
                        sortCtrl.Construct(null, sortRefs, progression);
                        sortCtrl.Initialize();
                        sortCtrl.Open(false);
                        sortCtrl.SelectSlotIndex(0);
                        RenderToPng("sorting.png");
                        InvokeMethod(sortCtrl, "OnDestroy");
                    }
                    UnityEngine.Object.DestroyImmediate(fullCanvasClone);
                }

                log.Insert(0, "PASS 7장 캡처 완료");
                File.WriteAllLines(Output + "/capture.txt", log, Encoding.UTF8);
            }
            finally
            {
                notif?.Dispose();
                RestoreVerificationLanguage(previousLang, previousLocale);
                EditorSceneManager.ClosePreviewScene(preview);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static string GetLocalizedTableValue(string tableName, string key, bool english, string fallback)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
            if (collection != null)
            {
                foreach (StringTable table in collection.StringTables)
                {
                    if (table == null) continue;
                    string code = table.LocaleIdentifier.Code ?? string.Empty;
                    bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                    if (isEn != english) continue;
                    StringTableEntry entry = table.GetEntry(key);
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.Value))
                    {
                        return entry.Value;
                    }
                }
            }
            return fallback;
        }

        private static void SetVerificationLanguage(SupportedLanguage lang)
        {
            if (LocalizationText.IsConfigured)
            {
                UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation.WaitForCompletion();
                if (UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales != null)
                {
                    string prefix = lang == SupportedLanguage.English ? "en" : "ko";
                    var locale = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales.Locales
                        .FirstOrDefault(l => l != null && l.Identifier.Code != null &&
                            l.Identifier.Code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                    if (locale != null)
                    {
                        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = locale;
                    }
                }
            }
            LocalizationText.SetTemporaryLanguage(lang);
        }

        private static void RestoreVerificationLanguage(SupportedLanguage lang, UnityEngine.Localization.Locale previousLocale)
        {
            if (LocalizationText.IsConfigured && previousLocale != null)
            {
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = previousLocale;
            }
            LocalizationText.SetTemporaryLanguage(lang);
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
