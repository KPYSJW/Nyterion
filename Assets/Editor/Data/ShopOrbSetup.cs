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
using Nytherion.Core.Systems;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Stage;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.Services;
using Nytherion.UI.Controllers;
using Nytherion.UI.Inventory;
using Nytherion.UI.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class ShopOrbSetup
    {
        private const string OutputDir = "output/shop-orb";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string CouponRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/CouponPiece.asset";
        private const string ExpiredCouponPath = "Assets/Nytherion/Data/ScriptableObjects/Progression/ExpiredCoupon_Milestone.asset";
        private const string MilestoneDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Progression/MilestoneDatabase.asset";

        private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly BindingFlags NonPublicStatic = BindingFlags.Static | BindingFlags.NonPublic;

        static ShopOrbSetup()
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

            if (File.Exists(OutputDir + "/stage1-apply-ratio.request"))
            {
                File.Delete(OutputDir + "/stage1-apply-ratio.request");
                Directory.CreateDirectory(OutputDir);
                try
                {
                    ApplyGameSceneValueRatio();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(OutputDir + "/stage1-apply-ratio.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(OutputDir + "/stage1-verify.request"))
            {
                File.Delete(OutputDir + "/stage1-verify.request");
                Directory.CreateDirectory(OutputDir);
                try
                {
                    VerifyStage1();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(OutputDir + "/stage1-verify.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }
        }

        public static bool CheckDirtySceneAndClassify(Scene scene, out string reportText, out bool hasNonLayoutDiff)
        {
            hasNonLayoutDiff = false;
            reportText = "CLEAN";
            if (!scene.IsValid() || !scene.isLoaded || !scene.isDirty)
            {
                return true;
            }

            string diskPath = scene.path;
            if (string.IsNullOrEmpty(diskPath) || !File.Exists(diskPath))
            {
                hasNonLayoutDiff = true;
                reportText = "DIRTY_NO_DISK_FILE";
                return false;
            }

            Directory.CreateDirectory(OutputDir);
            string copyPath = OutputDir + "/" + scene.name + "-dirty-copy.unity";
            if (!EditorSceneManager.SaveScene(scene, copyPath, true))
            {
                hasNonLayoutDiff = true;
                reportText = "FAILED_SAVE_COPY";
                return false;
            }

            string[] diskLines = File.ReadAllLines(diskPath);
            string[] copyLines = File.ReadAllLines(copyPath);

            var sb = new StringBuilder();
            int diffCount = 0;
            int nonLayoutCount = 0;
            int maxLen = Math.Max(diskLines.Length, copyLines.Length);
            if (diskLines.Length != copyLines.Length)
            {
                hasNonLayoutDiff = true;
                sb.AppendLine($"Line count differs: disk={diskLines.Length}, copy={copyLines.Length}");
            }

            for (int i = 0; i < maxLen; i++)
            {
                string a = i < diskLines.Length ? diskLines[i] : "<EOF>";
                string b = i < copyLines.Length ? copyLines[i] : "<EOF>";
                if (a == b) continue;
                diffCount++;
                bool isLayoutOnly = IsAutoLayoutLine(a) && IsAutoLayoutLine(b);
                if (!isLayoutOnly)
                {
                    nonLayoutCount++;
                    if (nonLayoutCount <= 40)
                    {
                        sb.AppendLine($"L{i + 1} DISK: {a}");
                        sb.AppendLine($"L{i + 1} COPY: {b}");
                    }
                }
            }

            if (nonLayoutCount > 0)
            {
                hasNonLayoutDiff = true;
            }

            sb.Insert(0, $"totalDiffLines={diffCount}, nonLayoutDiffLines={nonLayoutCount}\n");
            reportText = sb.ToString();
            File.WriteAllText(OutputDir + "/dirty-diff.txt", reportText, Encoding.UTF8);
            return !hasNonLayoutDiff;
        }

        private static bool IsAutoLayoutLine(string line)
        {
            string trimmed = line.Trim();
            return trimmed.StartsWith("m_AnchoredPosition:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_SizeDelta:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_LocalPosition:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_AnchorMin:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_AnchorMax:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_Pivot:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_VerticalScrollbarValue:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_HorizontalScrollbarValue:", StringComparison.Ordinal);
        }

        [MenuItem("Tools/Nytherion/Shop/1단계 GameScene 분해 비율 0.15 적용")]
        public static void ApplyGameSceneValueRatio()
        {
            Directory.CreateDirectory(OutputDir);
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded)
            {
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                if (!CheckDirtySceneAndClassify(scene, out string dirtyReport, out bool hasNonLayoutDiff))
                {
                    File.WriteAllText(
                        OutputDir + "/stage1-apply-ratio.txt",
                        "BLOCKED_DIRTY_SCENE\n" + dirtyReport,
                        Encoding.UTF8);
                    return;
                }

                InventoryDismantlePanel[] panels = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<InventoryDismantlePanel>(true))
                    .ToArray();
                Require(panels.Length > 0, "GameScene에 InventoryDismantlePanel이 없습니다.");

                var sb = new StringBuilder();
                foreach (InventoryDismantlePanel panel in panels)
                {
                    var so = new SerializedObject(panel);
                    SerializedProperty ratioProp = so.FindProperty("valueRatio");
                    Require(ratioProp != null, "valueRatio 직렬화 필드를 찾을 수 없습니다.");
                    float before = ratioProp.floatValue;
                    ratioProp.floatValue = InventoryDataManager.EquipmentRefundRatio;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(panel);
                    sb.AppendLine($"Updated {panel.name}.valueRatio: {before} -> {ratioProp.floatValue}");
                }

                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "GameScene 저장 실패");
                File.WriteAllText(
                    OutputDir + "/stage1-apply-ratio.txt",
                    "PASS\n" + sb + "dirtyCheck=" + dirtyReport,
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

        [MenuItem("Tools/Nytherion/Shop/1단계 값·지급·경제·업적 검증")]
        public static void VerifyStage1()
        {
            Directory.CreateDirectory(OutputDir);
            var report = new List<string>();

            Scene activeScene = SceneManager.GetActiveScene();
            int activeRootCountBefore = activeScene.IsValid() ? activeScene.rootCount : 0;

            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            Require(database != null, "ItemDatabaseSO 로드 실패");

            FieldInfo dbInitField = typeof(ItemDatabase).GetField("isInitialized", NonPublicStatic);
            FieldInfo dbTableField = typeof(ItemDatabase).GetField("itemTable", NonPublicStatic);
            bool prevDbInit = dbInitField != null && (bool)dbInitField.GetValue(null);
            object prevDbTable = dbTableField?.GetValue(null);
            dbInitField?.SetValue(null, false);
            ItemDatabase.Initialize(database);

            Scene preview = EditorSceneManager.NewPreviewScene();
            var createdAssets = new List<Object>();
            try
            {
                VerifyPricingAndCoupon(preview, createdAssets, report);
                VerifyPayoutRollbackAndDoubleTap(preview, createdAssets, report);
                VerifySaveLoadAndLegacyShopStock(preview, createdAssets, report);
                VerifyDismantleAndSellRatiosAndBonuses(preview, createdAssets, report);
                VerifyEconomy1000DrawsPerChapter(preview, createdAssets, report);
                VerifyExpiredCouponAchievement(preview, createdAssets, report);

                // 활성 씬에 누수 오브젝트가 없는지 확인
                int activeRootCountAfter = activeScene.IsValid() ? activeScene.rootCount : 0;
                Require(activeRootCountBefore == activeRootCountAfter,
                    $"활성 씬 루트 개수 변경 감지: before={activeRootCountBefore}, after={activeRootCountAfter}");
                report.Add($"PASS 활성 씬 격리: 루트 수 유지 ({activeRootCountBefore})");

                File.WriteAllLines(OutputDir + "/stage1-verify.txt", report, Encoding.UTF8);
                Debug.Log("[ShopOrbSetup] 1단계 검증 PASS\n" + string.Join("\n", report));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (Object asset in createdAssets)
                {
                    if (asset != null) Object.DestroyImmediate(asset);
                }
                dbInitField?.SetValue(null, prevDbInit);
                dbTableField?.SetValue(null, prevDbTable);
            }
        }

        private sealed class TestRig
        {
            public GameObject Root;
            public CurrencyDataManager Currency;
            public InventoryDataManager Inventory;
            public SaveLoadManager SaveLoad;
            public StageManager Stage;
            public RelicManager Relic;
            public ProgressionManager Progression;
            public ShopManager Shop;
            public int SaveCount;
        }

        private static TestRig CreateRig(Scene preview, List<Object> createdAssets, int maxSlots = 40)
        {
            var rig = new TestRig();
            rig.Root = new GameObject("ShopStage1Rig");
            SceneManager.MoveGameObjectToScene(rig.Root, preview);

            rig.SaveLoad = rig.Root.AddComponent<SaveLoadManager>();
            // 실제 사용자 저장 파일을 절대 읽거나 쓰지 않도록 임시 경로의 JsonSaveService 주입
            string fakeSavePath = Path.Combine(Path.GetFullPath(OutputDir), "fake-save-" + Guid.NewGuid().ToString("N") + ".json");
            typeof(SaveLoadManager).GetField("saveService", NonPublicInstance)?.SetValue(rig.SaveLoad, new JsonSaveService(fakeSavePath));
            typeof(SaveLoadManager).GetField("OnSaveGameCalledForTest", NonPublicInstance)?.SetValue(rig.SaveLoad, (Action)(() => rig.SaveCount++));

            rig.Currency = rig.Root.AddComponent<CurrencyDataManager>();
            rig.Currency.Construct(rig.SaveLoad);
            rig.Currency.Initialize();

            rig.Inventory = rig.Root.AddComponent<InventoryDataManager>();
            typeof(InventoryDataManager).GetField("maxSlotCount", NonPublicInstance)?.SetValue(rig.Inventory, maxSlots);
            rig.Inventory.Construct(rig.SaveLoad);
            rig.Inventory.Initialize();

            rig.Stage = rig.Root.AddComponent<StageManager>();
            rig.Relic = rig.Root.AddComponent<RelicManager>();
            RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            Require(relicDb != null, "RelicDatabase.asset 로드 실패");
            typeof(RelicManager).GetField("relicDatabaseSO", NonPublicInstance)?.SetValue(rig.Relic, relicDb);
            typeof(RelicManager).GetMethod("Awake", NonPublicInstance)?.Invoke(rig.Relic, null);
            rig.Relic.Initialize();

            rig.Progression = rig.Root.AddComponent<ProgressionManager>();
            MilestoneDatabaseSO sourceDb = AssetDatabase.LoadAssetAtPath<MilestoneDatabaseSO>(MilestoneDatabasePath);
            Require(sourceDb != null, "MilestoneDatabase 로드 실패");
            MilestoneDatabaseSO milestoneDb = Object.Instantiate(sourceDb);
            MilestoneData expiredMilestone = AssetDatabase.LoadAssetAtPath<MilestoneData>(ExpiredCouponPath);
            if (expiredMilestone != null && !milestoneDb.allMilestones.Contains(expiredMilestone))
            {
                milestoneDb.allMilestones.Add(expiredMilestone);
            }
            createdAssets.Add(milestoneDb);
            typeof(ProgressionManager).GetField("milestoneDatabase", NonPublicInstance)?.SetValue(rig.Progression, milestoneDb);
            rig.Progression.Construct(null, rig.Relic);
            rig.Progression.Initialize();

            rig.Shop = rig.Root.AddComponent<ShopManager>();
            rig.Shop.Construct(rig.Currency, rig.SaveLoad, rig.Stage, rig.Inventory, rig.Relic, rig.Progression);
            rig.Shop.Initialize();

            return rig;
        }

        private static void SetChapter(StageManager stage, int chapter, List<Object> createdAssets, bool fireEvent = false)
        {
            StageData data = ScriptableObject.CreateInstance<StageData>();
            data.chapterNumber = chapter;
            createdAssets.Add(data);
            typeof(StageManager).GetProperty("CurrentStage")?.SetValue(stage, data);
            if (fireEvent)
            {
                Delegate del = (Delegate)typeof(StageManager).GetField("OnChapterChanged", NonPublicInstance)?.GetValue(stage);
                del?.DynamicInvoke();
            }
        }

        private static void PlaceCouponRelic(RelicManager relicManager, List<Object> createdAssets, int row, int col, bool disabled = false)
        {
            RelicData source = AssetDatabase.LoadAssetAtPath<RelicData>(CouponRelicPath);
            Require(source != null, "CouponPiece.asset 로드 실패");
            RelicData clone = Object.Instantiate(source);
            clone.isDisabled = disabled;
            createdAssets.Add(clone);

            RelicBlock block = new RelicBlock(clone);
            var placed = (Dictionary<string, Vector2Int>)typeof(RelicManager).GetField("placedBlockPositions", NonPublicInstance).GetValue(relicManager);
            var grid = (RelicGrid)typeof(RelicManager).GetField("logicGrid", NonPublicInstance).GetValue(relicManager);
            grid.PlaceBlock(block, row, col);
            placed[block.BlockId] = new Vector2Int(col, row);
        }

        private static void ClearRelics(RelicManager relicManager)
        {
            var placed = (Dictionary<string, Vector2Int>)typeof(RelicManager).GetField("placedBlockPositions", NonPublicInstance).GetValue(relicManager);
            placed.Clear();
            typeof(RelicManager).GetField("logicGrid", NonPublicInstance).SetValue(relicManager, new RelicGrid(5, 5));
        }

        private static void VerifyPricingAndCoupon(Scene preview, List<Object> createdAssets, List<string> report)
        {
            TestRig rig = CreateRig(preview, createdAssets, 100);
            int[] baseByChapter = { 300, 400, 500, 600, 600 };

            for (int ch = 1; ch <= 5; ch++)
            {
                SetChapter(rig.Stage, ch, createdAssets, fireEvent: true);
                Require(rig.Shop.RerollCount == 0, $"챕터 {ch} 전환 시 rerollCount 초기화 실패");
                for (int r = 0; r <= 3; r++)
                {
                    int expectedNoCoupon = baseByChapter[ch - 1] + r * 50;
                    int expectedWithCoupon = Mathf.RoundToInt(expectedNoCoupon * 0.85f);

                    ClearRelics(rig.Relic);
                    Require(ShopManager.GetGoldDrawCost(ch, r, false) == expectedNoCoupon,
                        $"Ch{ch} r={r} 노쿠폰 비용 불일치");
                    Require(ShopManager.GetGoldDrawCost(ch, r, true) == expectedWithCoupon,
                        $"Ch{ch} r={r} 쿠폰 비용 불일치");

                    if (r == rig.Shop.RerollCount)
                    {
                        // 표시 값 == 실제 차감액 검증 (노쿠폰)
                        int displayed = rig.Shop.CurrentRerollCost;
                        Require(displayed == expectedNoCoupon, $"표시값 불일치: {displayed} != {expectedNoCoupon}");
                        rig.Currency.SetCurrency(CurrencyType.Gold, 10000);
                        int goldBefore = rig.Currency.GetGold();
                        ShopDrawResult res = rig.Shop.DrawEquipment(false);
                        Require(res.Success && goldBefore - rig.Currency.GetGold() == displayed && res.SpentAmount == displayed,
                            $"Ch{ch} r={r} 노쿠폰 실제 차감 불일치");
                    }
                }
            }

            // 쿠폰 1개, 쿠폰 2개(중복 할인 없음), 비활성 쿠폰, 고급 뽑기(횟수 미증가·할인 미적용)
            SetChapter(rig.Stage, 1, createdAssets, fireEvent: true);
            rig.Inventory.EnsureSlotCapacity(200);
            ClearRelics(rig.Relic);
            PlaceCouponRelic(rig.Relic, createdAssets, 0, 0, disabled: true);
            Require(rig.Shop.CurrentRerollCost == 300, "비활성 쿠폰은 할인되면 안 됨");

            ClearRelics(rig.Relic);
            PlaceCouponRelic(rig.Relic, createdAssets, 0, 0, disabled: false);
            PlaceCouponRelic(rig.Relic, createdAssets, 0, 1, disabled: false);
            Require(rig.Shop.CurrentRerollCost == 255, $"쿠폰 2개여도 15% 한 번만 적용: got {rig.Shop.CurrentRerollCost}");

            rig.Currency.SetCurrency(CurrencyType.Gold, 1000);
            int beforeCouponDraw = rig.Currency.GetGold();
            ShopDrawResult couponRes = rig.Shop.DrawEquipment(false);
            Require(couponRes.Success && beforeCouponDraw - rig.Currency.GetGold() == 255 && rig.Shop.RerollCount == 1,
                "쿠폰 적용 골드 뽑기 차감/횟수 불일치");

            // 고급 뽑기는 토큰 1개, rerollCount 유지
            rig.Currency.SetCurrency(CurrencyType.Token, 3);
            int tokenBefore = rig.Currency.GetTokens();
            int rerollBeforeAdv = rig.Shop.RerollCount;
            ShopDrawResult advRes = rig.Shop.DrawEquipment(true);
            Require(advRes.Success && tokenBefore - rig.Currency.GetTokens() == 1 && rig.Shop.RerollCount == rerollBeforeAdv,
                "고급 뽑기 토큰 차감 또는 횟수 유지 실패");

            // 챕터 변경 시 초기화 확인
            SetChapter(rig.Stage, 2, createdAssets, fireEvent: true);
            Require(rig.Shop.RerollCount == 0 && rig.Shop.CurrentRerollCost == 340,
                $"챕터 변경 초기화 실패: reroll={rig.Shop.RerollCount}, cost={rig.Shop.CurrentRerollCost}");

            // CouponPiece.asset 설명 확인
            RelicData couponAsset = AssetDatabase.LoadAssetAtPath<RelicData>(CouponRelicPath);
            Require(couponAsset.description_KR.Contains("뽑기 골드 비용 -15%") &&
                    couponAsset.description_EN.Contains("draw gold cost -15%"),
                "CouponPiece 설명 문구 미갱신");

            Object.DestroyImmediate(rig.Root);
            report.Add("PASS 값·쿠폰: 챕터 1~5/반복 0~3/쿠폰 0·1·2·비활성 표시값=차감액, 챕터 변경 초기화, 고급 뽑기 횟수 유지");
        }

        private static void VerifyPayoutRollbackAndDoubleTap(Scene preview, List<Object> createdAssets, List<string> report)
        {
            TestRig rig = CreateRig(preview, createdAssets, 20);
            SetChapter(rig.Stage, 1, createdAssets, fireEvent: true);

            // 빈칸 4개만 남기기
            WeaponData dummy = ItemDatabase.GetAllItems().OfType<WeaponData>().First(w => w.IsRuntimeAvailable);
            for (int i = 0; i < 16; i++)
            {
                Require(rig.Inventory.AddItem(dummy, 1), "더미 채우기 실패");
            }
            Require(rig.Inventory.GetEmptySlotCount() == 4, $"빈칸 4개 준비 실패: {rig.Inventory.GetEmptySlotCount()}");

            rig.Currency.SetCurrency(CurrencyType.Gold, 1000);
            rig.Currency.SetCurrency(CurrencyType.Token, 5);
            rig.SaveCount = 0;

            ShopDrawResult bagFull = rig.Shop.DrawEquipment(false);
            Require(!bagFull.Success && bagFull.FailureReason == ShopDrawFailureReason.InsufficientInventorySpace &&
                    rig.Currency.GetGold() == 1000 && rig.Inventory.GetEmptySlotCount() == 4 &&
                    rig.Shop.RerollCount == 0 && rig.SaveCount == 0,
                "빈칸 4개 실패 시 상태 유지 실패");

            // 빈칸 5개 확보
            Require(rig.Inventory.RemoveItemFromSlot(0, 1), "슬롯 비우기 실패");
            Require(rig.Inventory.GetEmptySlotCount() == 5, "빈칸 5개 준비 실패");

            // 골드 부족
            rig.Currency.SetCurrency(CurrencyType.Gold, 299);
            rig.SaveCount = 0;
            ShopDrawResult noGold = rig.Shop.DrawEquipment(false);
            Require(!noGold.Success && noGold.FailureReason == ShopDrawFailureReason.InsufficientGold &&
                    rig.Currency.GetGold() == 299 && rig.Inventory.GetEmptySlotCount() == 5 && rig.SaveCount == 0,
                "골드 부족 실패 시 상태 유지 실패");

            // 토큰 부족
            rig.Currency.SetCurrency(CurrencyType.Token, 0);
            rig.SaveCount = 0;
            ShopDrawResult noToken = rig.Shop.DrawEquipment(true);
            Require(!noToken.Success && noToken.FailureReason == ShopDrawFailureReason.InsufficientToken &&
                    rig.Currency.GetTokens() == 0 && rig.Inventory.GetEmptySlotCount() == 5 && rig.SaveCount == 0,
                "토큰 부족 실패 시 상태 유지 실패");

            // 중간 실패 주입 -> 완전 롤백
            rig.Currency.SetCurrency(CurrencyType.Gold, 1000);
            rig.SaveCount = 0;
            FieldInfo beforeCommitField = typeof(ShopManager).GetField("BeforeCommitForTest", NonPublicInstance);
            Require(beforeCommitField != null, "ShopManager.BeforeCommitForTest 필드를 찾지 못했습니다.");
            ILogHandler previousLogHandler = Debug.unityLogger.logHandler;
            var errorSuppressor = new ExpectedErrorSuppressingLogHandler(previousLogHandler, "Injected mid-transaction failure");
            ShopDrawResult rollbackRes;
            try
            {
                Debug.unityLogger.logHandler = errorSuppressor;
                beforeCommitField.SetValue(rig.Shop, (Action)(() => throw new InvalidOperationException("Injected mid-transaction failure")));
                rollbackRes = rig.Shop.DrawEquipment(false);
            }
            finally
            {
                Debug.unityLogger.logHandler = previousLogHandler;
                beforeCommitField.SetValue(rig.Shop, null);
            }
            Require(errorSuppressor.SuppressedCount == 1,
                $"중간 실패 주입 오류 로그 필터 횟수 불일치: expected=1, actual={errorSuppressor.SuppressedCount}");
            Require(!rollbackRes.Success && rollbackRes.FailureReason == ShopDrawFailureReason.Other &&
                    rig.Currency.GetGold() == 1000 && rig.Inventory.GetEmptySlotCount() == 5 &&
                    rig.Shop.RerollCount == 0 && rig.SaveCount == 0,
                $"중간 실패 롤백 불완전: gold={rig.Currency.GetGold()}, empty={rig.Inventory.GetEmptySlotCount()}, save={rig.SaveCount}");

            // 연타(재진입) 차단 + 성공 시 5개 추가 및 저장 정확히 1회
            ShopDrawResult reentrantRes = default;
            beforeCommitField.SetValue(rig.Shop, (Action)(() => { reentrantRes = rig.Shop.DrawEquipment(false); }));
            rig.SaveCount = 0;
            ShopDrawResult successRes = rig.Shop.DrawEquipment(false);
            beforeCommitField.SetValue(rig.Shop, null);
            Require(successRes.Success && successRes.DrawnEquipment.Count == 5 &&
                    !reentrantRes.Success && reentrantRes.FailureReason == ShopDrawFailureReason.Busy &&
                    rig.Currency.GetGold() == 700 && rig.Inventory.GetEmptySlotCount() == 0 &&
                    rig.Shop.RerollCount == 1 && rig.SaveCount == 1,
                $"성공/연타/단일저장 검증 실패: ok={successRes.Success}, reentrant={reentrantRes.FailureReason}, gold={rig.Currency.GetGold()}, empty={rig.Inventory.GetEmptySlotCount()}, saveCount={rig.SaveCount}");

            Object.DestroyImmediate(rig.Root);
            report.Add("PASS 지급·롤백·연타: 빈칸4/골드부족/토큰부족 무변경, 중간 실패 완전 롤백, 연타 Busy 차단, 성공 시 5개 추가+저장 1회");
        }

        private static void VerifySaveLoadAndLegacyShopStock(Scene preview, List<Object> createdAssets, List<string> report)
        {
            TestRig rig = CreateRig(preview, createdAssets, 40);
            Require(rig.Inventory.GetOccupiedSlotCount() == 0, "초기화 시 무료 진열/공짜 장비 없어야 함");

            // 1) 옛 shopStockData 포함 세이브 로드 -> 오류 없고 공짜 장비 0개
            WeaponData sample = ItemDatabase.GetAllItems().OfType<WeaponData>().First(w => w.IsRuntimeAvailable);
            SaveData legacyData = new SaveData
            {
                shopRerollCount = 2,
                shopStockData = new List<ShopStockState>
                {
                    new ShopStockState { shopName = "Village Shop", shopItemId = "old1", itemId = sample.ID, rarity = Rarity.Legendary, price = 100, remainingStock = 1 }
                }
            };
            legacyData.currencyTypes.Add(CurrencyType.Gold);
            legacyData.currencyAmounts.Add(500);
            legacyData.currencyTypes.Add(CurrencyType.Token);
            legacyData.currencyAmounts.Add(2);

            string legacyJson = JsonUtility.ToJson(legacyData);
            SaveData parsedLegacy = JsonUtility.FromJson<SaveData>(legacyJson);
            rig.Currency.LoadFromSaveData(parsedLegacy);
            rig.Inventory.LoadFromSaveData(parsedLegacy);
            rig.Shop.LoadFromSaveData(parsedLegacy);
            Require(rig.Shop.RerollCount == 2 && rig.Inventory.GetOccupiedSlotCount() == 0 &&
                    rig.Shop.GetShopItems("Village Shop") == null,
                "옛 shopStockData 로드 시 공짜 장비/진열이 남았습니다.");

            // 2) shopStockData 없는 세이브 로드
            SaveData emptyData = new SaveData { shopRerollCount = 0 };
            emptyData.currencyTypes.Add(CurrencyType.Gold);
            emptyData.currencyAmounts.Add(1000);
            emptyData.currencyTypes.Add(CurrencyType.Token);
            emptyData.currencyAmounts.Add(3);
            rig.Currency.LoadFromSaveData(emptyData);
            rig.Inventory.LoadFromSaveData(emptyData);
            rig.Shop.LoadFromSaveData(emptyData);
            Require(rig.Inventory.GetOccupiedSlotCount() == 0 && rig.Shop.RerollCount == 0, "빈 세이브 로드 오류");

            // 3) 뽑기 후 저장 -> 불러오기 왕복 일치
            SetChapter(rig.Stage, 1, createdAssets, fireEvent: true);
            ShopDrawResult draw = rig.Shop.DrawEquipment(false);
            Require(draw.Success, "왕복 저장 테스트 뽑기 실패");

            SaveData saved = new SaveData();
            rig.Currency.PopulateSaveData(saved);
            rig.Inventory.PopulateSaveData(saved);
            rig.Shop.PopulateSaveData(saved);
            string roundTripJson = JsonUtility.ToJson(saved);

            TestRig restored = CreateRig(preview, createdAssets, 40);
            SaveData loaded = JsonUtility.FromJson<SaveData>(roundTripJson);
            restored.Currency.LoadFromSaveData(loaded);
            restored.Inventory.LoadFromSaveData(loaded);
            restored.Shop.LoadFromSaveData(loaded);

            Require(restored.Currency.GetGold() == rig.Currency.GetGold() &&
                    restored.Shop.RerollCount == 1 &&
                    restored.Inventory.GetOccupiedSlotCount() == 5,
                "저장·불러오기 골드/리롤횟수/장비수 불일치");

            for (int i = 0; i < 5; i++)
            {
                var orig = rig.Inventory.GetSlot(i).item as EquipmentData;
                var rest = restored.Inventory.GetSlot(i).item as EquipmentData;
                Require(orig != null && rest != null &&
                        orig.ID == rest.ID && orig.rarity == rest.rarity && orig.instanceId == rest.instanceId,
                    $"슬롯 {i} 장비 복원 불일치");
            }

            Object.DestroyImmediate(rig.Root);
            Object.DestroyImmediate(restored.Root);
            report.Add("PASS 저장·불러오기: 옛 shopStockData/없는 데이터 모두 오류·공짜 장비 0건, 뽑기 후 저장·불러오기 장비/등급/골드 일치");
        }

        private static void VerifyDismantleAndSellRatiosAndBonuses(Scene preview, List<Object> createdAssets, List<string> report)
        {
            // 4곳 비율 0.15 검증 (상수 3곳 + 코드 기본값 + GameScene 직렬화 값)
            Require(Mathf.Approximately(InventoryDataManager.EquipmentRefundRatio, 0.15f), "EquipmentRefundRatio != 0.15");
            Require(Mathf.Approximately(SellSlotUI.SELL_PRICE_RATIO, 0.15f), "SellSlotUI.SELL_PRICE_RATIO != 0.15");
            float shopUiRatio = (float)typeof(ShopUI).GetField("SELL_PRICE_RATIO", NonPublicStatic).GetRawConstantValue();
            Require(Mathf.Approximately(shopUiRatio, 0.15f), "ShopUI.SELL_PRICE_RATIO != 0.15");

            GameObject tmpPanelGo = new GameObject("TmpDismantlePanel");
            SceneManager.MoveGameObjectToScene(tmpPanelGo, preview);
            InventoryDismantlePanel tmpPanel = tmpPanelGo.AddComponent<InventoryDismantlePanel>();
            float defaultRatio = (float)typeof(InventoryDismantlePanel).GetField("valueRatio", NonPublicInstance).GetValue(tmpPanel);
            Require(Mathf.Approximately(defaultRatio, 0.15f), $"InventoryDismantlePanel 기본 valueRatio={defaultRatio} != 0.15");
            Object.DestroyImmediate(tmpPanelGo);

            // GameScene.unity 직렬화 값 확인
            string gameSceneText = File.ReadAllText(GameScenePath);
            Require(gameSceneText.Contains("valueRatio: 0.15") && !gameSceneText.Contains("valueRatio: 0.7"),
                "GameScene.unity의 InventoryDismantlePanel.valueRatio가 0.15가 아닙니다.");

            // 골드 세트 보너스 + 초월 골드 러쉬 활성 상태에서 분해·판매 시 추가 골드 0, 피버 누적 0, 일반 골드는 보너스 유지
            TestRig rig = CreateRig(preview, createdAssets, 20);
            rig.Currency.SetCurrency(CurrencyType.Gold, 100);

            GameObject playerGo = new GameObject("BonusTestPlayer");
            SceneManager.MoveGameObjectToScene(playerGo, preview);
            EventManager eventMgr = playerGo.AddComponent<EventManager>();
            GoldAcquisitionSetBonusRuntime goldSetRuntime = playerGo.AddComponent<GoldAcquisitionSetBonusRuntime>();
            var goldSetEffect = new GoldAcquisitionSetBonusEffect
            {
                baseGoldGainBonus = 0.5f,
                feverBonusPerStack = 0.2f,
                maxFeverStacks = 5,
                feverWindow = 10f
            };
            // CurrencyDataManager 직접 바인딩
            typeof(GoldAcquisitionSetBonusRuntime).GetField("currencyDataManager", NonPublicInstance)?.SetValue(goldSetRuntime, rig.Currency);
            rig.Currency.OnDataChanged += (Action<CurrencyChangeData>)Delegate.CreateDelegate(
                typeof(Action<CurrencyChangeData>), goldSetRuntime,
                typeof(GoldAcquisitionSetBonusRuntime).GetMethod("HandleCurrencyChanged", NonPublicInstance));
            var bonusesDict = (Dictionary<GoldAcquisitionSetBonusEffect, GoldAcquisitionSetBonusValues>)
                typeof(GoldAcquisitionSetBonusRuntime).GetField("bonuses", NonPublicInstance).GetValue(goldSetRuntime);
            bonusesDict[goldSetEffect] = new GoldAcquisitionSetBonusValues
            {
                BaseGoldGainBonus = 0.5f,
                FeverBonusPerStack = 0.2f,
                MaxFeverStacks = 5,
                FeverWindow = 10f
            };
            typeof(GoldAcquisitionSetBonusRuntime).GetMethod("Recalculate", NonPublicInstance).Invoke(goldSetRuntime, null);

            var goldenRush = new GoldenRushEffect { goldWindow = 10f, goldGainBonus = 0.5f };
            typeof(GoldenRushEffect).GetField("currencyDataManager", NonPublicInstance)?.SetValue(goldenRush, rig.Currency);
            typeof(GoldenRushEffect).GetField("goldWindowEnd", NonPublicInstance)?.SetValue(goldenRush, Time.time + 100f);
            rig.Currency.OnDataChanged += (Action<CurrencyChangeData>)Delegate.CreateDelegate(
                typeof(Action<CurrencyChangeData>), goldenRush,
                typeof(GoldenRushEffect).GetMethod("HandleCurrencyChanged", NonPublicInstance));

            // 1. 분해: 예상 금액 == 지급액, 추가 골드 0, 피버 0
            WeaponData sample = Object.Instantiate(ItemDatabase.GetAllItems().OfType<WeaponData>().First(w => w.IsRuntimeAvailable));
            sample.ApplyRarityStats(sample.ClampRarity(sample.rarity));
            sample.baseValue = 1000;
            createdAssets.Add(sample);
            Require(rig.Inventory.AddEquipmentInstance(sample), "분해 테스트 장비 추가 실패");
            Require(rig.Inventory.StageForDismantle(0, sample), "분해 등록 실패");
            long expectedDismantle = rig.Inventory.GetDismantleGold(InventoryDataManager.EquipmentRefundRatio);
            Require(expectedDismantle == 150, $"분해 예상 금액 불일치: {expectedDismantle}");

            int goldBeforeDismantle = rig.Currency.GetGold();
            Require(rig.Inventory.DismantleEquipment(rig.Currency, InventoryDataManager.EquipmentRefundRatio), "분해 실행 실패");
            Require(rig.Currency.GetGold() == goldBeforeDismantle + 150,
                $"분해 골드에 보너스가 붙었습니다: expected={goldBeforeDismantle + 150}, actual={rig.Currency.GetGold()}");
            Require(goldSetRuntime.CurrentFeverStacks == 0,
                $"분해 골드로 피버가 누적되었습니다: stacks={goldSetRuntime.CurrentFeverStacks}");

            // 2. 판매(AddUnmodifiedCurrency(..., excludeGoldGainBonuses: true)): 추가 골드 0, 피버 0
            int goldBeforeSell = rig.Currency.GetGold();
            rig.Currency.AddUnmodifiedCurrency(CurrencyType.Gold, 150, excludeGoldGainBonuses: true);
            Require(rig.Currency.GetGold() == goldBeforeSell + 150 && goldSetRuntime.CurrentFeverStacks == 0,
                "판매 지급에 보너스 또는 피버가 적용되었습니다.");

            // 3. 일반 골드 획득(적 처치 등): 세트 보너스 + 피버 + 골드 러쉬 정상 적용
            int goldBeforeNormal = rig.Currency.GetGold();
            rig.Currency.AddCurrency(CurrencyType.Gold, 100);
            int normalGain = rig.Currency.GetGold() - goldBeforeNormal;
            Require(normalGain > 100 && goldSetRuntime.CurrentFeverStacks >= 1,
                $"일반 골드 보너스가 동작하지 않습니다: gain={normalGain}, fever={goldSetRuntime.CurrentFeverStacks}");

            Object.DestroyImmediate(playerGo);
            Object.DestroyImmediate(rig.Root);
            report.Add($"PASS 분해·판매 15% & 보너스 제외: 4곳 모두 0.15(씬 포함), 분해·판매 추가 골드 0/피버 0, 일반 골드 +100 -> +{normalGain}(피버 1)");
        }

        private static void VerifyEconomy1000DrawsPerChapter(Scene preview, List<Object> createdAssets, List<string> report)
        {
            TestRig rig = CreateRig(preview, createdAssets, 20);
            var summary = new StringBuilder();

            MethodInfo weightsMethod = typeof(ShopManager).GetMethod("GetRarityWeightsForChapter", NonPublicInstance);
            MethodInfo rollMethod = typeof(ShopManager).GetMethod("RollEquipmentWithWeights", NonPublicInstance);
            Require(weightsMethod != null && rollMethod != null, "ShopManager 추첨 리플렉션 메서드 누락");

            for (int ch = 1; ch <= 4; ch++)
            {
                var weights = (Dictionary<Rarity, int>)weightsMethod.Invoke(rig.Shop, new object[] { ch });
                long totalBaseValue = 0;
                long totalRefund = 0;
                const int draws = 1000;
                for (int d = 0; d < draws; d++)
                {
                    var batch = (List<EquipmentData>)rollMethod.Invoke(rig.Shop, new object[] { weights, ShopManager.DrawCount });
                    for (int i = 0; i < batch.Count; i++)
                    {
                        totalBaseValue += batch[i].baseValue;
                        totalRefund += Mathf.RoundToInt(batch[i].baseValue * InventoryDataManager.EquipmentRefundRatio);
                        Object.DestroyImmediate(batch[i]);
                    }
                }

                double avgBase = totalBaseValue / (double)draws;
                double avgRefund = totalRefund / (double)draws;
                int couponFirstCost = ShopManager.GetGoldDrawCost(ch, 0, true);
                Require(avgRefund < couponFirstCost,
                    $"Ch{ch} 경제 역전: 15% 환급 평균({avgRefund:F1}) >= 쿠폰 첫 뽑기 값({couponFirstCost})");
                summary.Append($"Ch{ch}(정가={avgBase:F0}, 15%={avgRefund:F1} < {couponFirstCost}) ");
            }

            Object.DestroyImmediate(rig.Root);
            report.Add("PASS 경제(챕터별 1,000회): " + summary.ToString().Trim());
        }

        private static void VerifyExpiredCouponAchievement(Scene preview, List<Object> createdAssets, List<string> report)
        {
            MilestoneData expiredAsset = AssetDatabase.LoadAssetAtPath<MilestoneData>(ExpiredCouponPath);
            Require(expiredAsset != null && expiredAsset.milestoneID == "ExpiredCoupon" &&
                    expiredAsset.targetValue == 10 &&
                    expiredAsset.description.Contains("장비 10개 뽑기"),
                "ExpiredCoupon_Milestone.asset 검증 실패");

            TestRig rig = CreateRig(preview, createdAssets, 40);
            SetChapter(rig.Stage, 1, createdAssets, fireEvent: true);
            rig.Currency.SetCurrency(CurrencyType.Gold, 5000);
            rig.Currency.SetCurrency(CurrencyType.Token, 5);

            // 쿠폰 미장착: 골드·고급 뽑기 모두 +0
            ClearRelics(rig.Relic);
            Require(rig.Shop.DrawEquipment(false).Success, "쿠폰 미장착 골드 뽑기 실패");
            Require(rig.Shop.DrawEquipment(true).Success, "쿠폰 미장착 고급 뽑기 실패");
            Require(rig.Progression.GetCurrentProgress("ExpiredCoupon") == 0,
                $"쿠폰 미장착 시 진행도가 올랐습니다: {rig.Progression.GetCurrentProgress("ExpiredCoupon")}");

            // 쿠폰 장착: 골드 뽑기 +5, 고급 뽑기 +5 -> 총 10 완료
            PlaceCouponRelic(rig.Relic, createdAssets, 0, 0, disabled: false);
            Require(rig.Shop.DrawEquipment(false).Success, "쿠폰 장착 골드 뽑기 실패");
            Require(rig.Progression.GetCurrentProgress("ExpiredCoupon") == 5,
                $"쿠폰 장착 골드 뽑기 후 진행도 불일치: {rig.Progression.GetCurrentProgress("ExpiredCoupon")}");
            Require(rig.Shop.DrawEquipment(true).Success, "쿠폰 장착 고급 뽑기 실패");
            Require(rig.Progression.IsMilestoneCompleted("ExpiredCoupon"),
                "쿠폰 장착 2회(10개) 뽑기 후 ExpiredCoupon 달성 실패");

            Object.DestroyImmediate(rig.Root);
            report.Add("PASS 업적 ExpiredCoupon: 쿠폰 미장착 +0, 쿠폰 장착 골드 +5 / 고급 +5 -> 10 달성");
        }

        private sealed class ExpectedErrorSuppressingLogHandler : ILogHandler
        {
            private readonly ILogHandler inner;
            private readonly string expectedSubstring;

            public int SuppressedCount { get; private set; }

            public ExpectedErrorSuppressingLogHandler(ILogHandler inner, string expectedSubstring)
            {
                this.inner = inner;
                this.expectedSubstring = expectedSubstring;
            }

            public void LogFormat(LogType logType, Object context, string format, params object[] args)
            {
                if (logType == LogType.Error)
                {
                    string formatted;
                    try
                    {
                        formatted = (args != null && args.Length > 0)
                            ? string.Format(format, args)
                            : (format ?? string.Empty);
                    }
                    catch (FormatException)
                    {
                        formatted = format ?? string.Empty;
                    }

                    if (formatted.Contains(expectedSubstring))
                    {
                        SuppressedCount++;
                        return;
                    }
                }

                inner.LogFormat(logType, context, format, args);
            }

            public void LogException(Exception exception, Object context)
            {
                inner.LogException(exception, context);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
