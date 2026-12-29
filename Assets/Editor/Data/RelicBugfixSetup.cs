using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    /// <summary>유물 버그 4건 검증 및 운명의 육면체 세트 설명 통일(Dice1~Dice6)을 수행합니다.</summary>
    [InitializeOnLoad]
    public static class RelicBugfixSetup
    {
        public const string OutputDir = "output/relic-bugfix";
        private const string VersionMarker = "relic-bugfix-v1";
        private const string OldDiceSetLabel = "[운명의 주사위 세트]";
        private const string NewDiceSetLabel = "[운명의 육면체 세트]";
        private const string OldDiceSetName = "운명의 주사위";
        private const float FloatTolerance = 0.001f;

        private const string DiceFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/DiceOfFate";
        private const string TreasureMapPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SimpleStats/TreasureMap.asset";
        private const string LuckyCoinPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SimpleStats/LuckyCoin.asset";
        private const string CrossSealPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/CrossSeal.asset";
        private const string FractalPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/Fractal.asset";
        private const string EyeOfAbyssPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/Elemental/EyeOfAbyss.asset";
        private const string ShamanStaffDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ShamanStaff.asset";
        private const string ImmortalSealPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/ImmortalSeal.asset";
        private const string WindupKeyPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/WindupKey.asset";
        private const string StarWhalePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/Mana/StarWhale.asset";
        private const string FryingPanPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/FryingPan.asset";

        private sealed class DiceSpec
        {
            public readonly string AssetName;
            public readonly string ExpectedDescriptionKr;
            public readonly string ExpectedDescriptionEn;

            public string AssetPath => $"{DiceFolder}/{AssetName}.asset";

            public DiceSpec(string assetName, string expectedDescriptionKr, string expectedDescriptionEn)
            {
                AssetName = assetName;
                ExpectedDescriptionKr = expectedDescriptionKr;
                ExpectedDescriptionEn = expectedDescriptionEn;
            }
        }

        private static readonly DiceSpec[] DiceSpecs =
        {
            new DiceSpec(
                "Dice1",
                "• 치명타 확률 +4% (레벨당 +0.8%)\n[운명의 육면체 세트]\n• 2/4/6세트: 직격 피해 -10~+20% / 0~+40% / +20~+60%",
                "• Crit Chance +4% (+0.8% / Lv)\n[Dice of Fate Set]\n• 2/4/6pc: Direct hit -10~+20% / 0~+40% / +20~+60%"),
            new DiceSpec(
                "Dice2",
                "• 치명타 피해 +15% (레벨당 +3%)\n[운명의 육면체 세트]\n• 2/4/6세트: 직격 피해 -10~+20% / 0~+40% / +20~+60%",
                "• Crit Damage +15% (+3% / Lv)\n[Dice of Fate Set]\n• 2/4/6pc: Direct hit -10~+20% / 0~+40% / +20~+60%"),
            new DiceSpec(
                "Dice3",
                "• 스킬 피해 +15% (레벨당 +3%)\n[운명의 육면체 세트]\n• 2/4/6세트: 직격 피해 -10~+20% / 0~+40% / +20~+60%",
                "• Skill Damage +15% (+3% / Lv)\n[Dice of Fate Set]\n• 2/4/6pc: Direct hit -10~+20% / 0~+40% / +20~+60%"),
            new DiceSpec(
                "Dice4",
                "• 공격력 +12% (레벨당 +2.4%)\n[운명의 육면체 세트]\n• 2/4/6세트: 직격 피해 -10~+20% / 0~+40% / +20~+60%",
                "• Attack +12% (+2.4% / Lv)\n[Dice of Fate Set]\n• 2/4/6pc: Direct hit -10~+20% / 0~+40% / +20~+60%"),
            new DiceSpec(
                "Dice5",
                "• 스킬 쿨타임 -10% (레벨당 -2%)\n[운명의 육면체 세트]\n• 2/4/6세트: 직격 피해 -10~+20% / 0~+40% / +20~+60%",
                "• Skill Cooldown -10% (-2% / Lv)\n[Dice of Fate Set]\n• 2/4/6pc: Direct hit -10~+20% / 0~+40% / +20~+60%"),
            new DiceSpec(
                "Dice6",
                "• 공격 속도 +10% (레벨당 +2%)\n[운명의 육면체 세트]\n• 2/4/6세트: 직격 피해 -10~+20% / 0~+40% / +20~+60%",
                "• Attack Speed +10% (+2% / Lv)\n[Dice of Fate Set]\n• 2/4/6pc: Direct hit -10~+20% / 0~+40% / +20~+60%")
        };

        static RelicBugfixSetup()
        {
            EditorApplication.update += Update;
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string setupRequest = OutputDir + "/setup.request";
            if (File.Exists(setupRequest))
            {
                File.Delete(setupRequest);
                try
                {
                    Apply();
                }
                catch (Exception error)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/setup.txt", VersionMarker + "\nFAIL: " + error);
                    Debug.LogException(error);
                }
                return;
            }

            string validateRequest = OutputDir + "/validate.request";
            if (File.Exists(validateRequest))
            {
                File.Delete(validateRequest);
                try
                {
                    ValidateAll();
                }
                catch (Exception error)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/validation.txt", VersionMarker + "\nFAIL: " + error);
                    Debug.LogException(error);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Relics/Relic Bugfix/Apply")]
        public static void Apply()
        {
            Directory.CreateDirectory(OutputDir);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            bool localizationDirty = false;
            int changedAssets = 0;
            var processed = new List<string>();

            foreach (DiceSpec spec in DiceSpecs)
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(spec.AssetPath);
                if (relic == null)
                {
                    throw new InvalidOperationException("주사위 유물 에셋 누락: " + spec.AssetPath);
                }

                string updatedKr = relic.description_KR != null
                    ? relic.description_KR.Replace(OldDiceSetLabel, NewDiceSetLabel)
                    : string.Empty;

                if (relic.description_KR != updatedKr)
                {
                    relic.description_KR = updatedKr;
                    EditorUtility.SetDirty(relic);
                    changedAssets++;
                }

                if (localization != null && UpdateKoreanLocalizationDescription(localization, relic))
                {
                    localizationDirty = true;
                }

                processed.Add(spec.AssetName);
            }

            if (localizationDirty && localization != null && localization.SharedData != null)
            {
                EditorUtility.SetDirty(localization.SharedData);
            }

            if (changedAssets > 0 || localizationDirty)
            {
                AssetDatabase.SaveAssets();
            }

            string localizationStatus = localization == null
                ? "건너뜀 (StringTableCollection 없음)"
                : (localizationDirty ? "한국어 테이블 갱신 완료" : "한국어 테이블 이미 일치");

            var output = new StringBuilder();
            output.AppendLine(VersionMarker);
            output.AppendLine($"PASS: 주사위 유물 {processed.Count}종 확인 완료 (변경 {changedAssets}건)");
            output.AppendLine($"현지화: {localizationStatus}");
            output.AppendLine("대상: " + string.Join(", ", processed));

            File.WriteAllText(OutputDir + "/setup.txt", output.ToString());
            Debug.Log($"[RelicBugfixSetup] 적용 완료 (변경 {changedAssets}건, 현지화: {localizationStatus})");
        }

        [MenuItem("Tools/Nytherion/Relics/Relic Bugfix/Validate")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            var failures = new List<string>();
            var report = new StringBuilder();

            ValidateCurrencyRelics(failures, report);
            ValidateAdjacentRelics(failures, report);
            ValidateShamanStaffAbyssEye(failures, report);
            ValidateCooldownPersistence(failures, report);
            ValidateDiceDescriptions(failures, report);

            string summary = failures.Count == 0
                ? "PASS: 유물 버그 4건 및 주사위 세트 이름 통일 전체 검증 통과"
                : $"FAIL: {failures.Count}건 실패";

            var fullOutput = new StringBuilder();
            fullOutput.AppendLine(VersionMarker);
            fullOutput.AppendLine(summary);
            fullOutput.Append(report);
            if (failures.Count > 0)
            {
                fullOutput.AppendLine();
                fullOutput.AppendLine("=== Failures ===");
                foreach (string failure in failures)
                {
                    fullOutput.AppendLine("- " + failure);
                }
            }

            File.WriteAllText(OutputDir + "/validation.txt", fullOutput.ToString());
            Debug.Log("[RelicBugfixSetup] " + summary);
        }

        #region 1. 보물지도 · 행운의 주화 검증

        private static void ValidateCurrencyRelics(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            report.AppendLine("=== 1. 보물지도 · 행운의 주화 골드 보너스 검증 ===");

            RelicData treasureMapAsset = AssetDatabase.LoadAssetAtPath<RelicData>(TreasureMapPath);
            RelicData luckyCoinAsset = AssetDatabase.LoadAssetAtPath<RelicData>(LuckyCoinPath);
            Check(treasureMapAsset != null, $"에셋 누락: {TreasureMapPath}", failures);
            Check(luckyCoinAsset != null, $"에셋 누락: {LuckyCoinPath}", failures);
            if (treasureMapAsset == null || luckyCoinAsset == null)
            {
                report.AppendLine("FAIL: 대상 에셋 로드 실패");
                return;
            }

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            try
            {
                GameObject root = CreateTempObject("CurrencyValidationRoot", previewScene, cleanup);
                RelicManager relicManager = CreateTempRelicManager(root);
                CurrencyDataManager currencyManager = root.AddComponent<CurrencyDataManager>();
                InvokeMethod(currencyManager, "Awake");
                currencyManager.Initialize();
                SetField(currencyManager, "cachedRelicManager", relicManager);
                SetField(currencyManager, "saveLoadManager", null);

                // 보물지도 1레벨: 10 -> +15, 침묵 시 +10
                RelicData treasureClone = CloneRelic(treasureMapAsset, 1, cleanup);
                RelicBlock treasureBlock = PlaceBlockDirect(relicManager, treasureClone, 2, 2);

                int beforeGold = currencyManager.GetGold();
                currencyManager.AddCurrency(CurrencyType.Gold, 10);
                int gainActive = currencyManager.GetGold() - beforeGold;
                Check(gainActive == 15, $"[TreasureMap] Lv1 활성 골드 증가={gainActive} (기대 15)", failures);

                treasureBlock.SetDisabled(true);
                beforeGold = currencyManager.GetGold();
                currencyManager.AddCurrency(CurrencyType.Gold, 10);
                int gainSilenced = currencyManager.GetGold() - beforeGold;
                Check(gainSilenced == 10, $"[TreasureMap] 침묵 골드 증가={gainSilenced} (기대 10)", failures);

                RemoveBlockDirect(relicManager, treasureBlock, 2, 2);

                // 행운의 주화 1레벨: 100 -> +125, 침묵 시 +100
                RelicData luckyClone = CloneRelic(luckyCoinAsset, 1, cleanup);
                RelicBlock luckyBlock = PlaceBlockDirect(relicManager, luckyClone, 2, 2);

                beforeGold = currencyManager.GetGold();
                currencyManager.AddCurrency(CurrencyType.Gold, 100);
                int coinActive = currencyManager.GetGold() - beforeGold;
                Check(coinActive == 125, $"[LuckyCoin] Lv1 활성 골드 증가={coinActive} (기대 125)", failures);

                luckyBlock.SetDisabled(true);
                beforeGold = currencyManager.GetGold();
                currencyManager.AddCurrency(CurrencyType.Gold, 100);
                int coinSilenced = currencyManager.GetGold() - beforeGold;
                Check(coinSilenced == 100, $"[LuckyCoin] 침묵 골드 증가={coinSilenced} (기대 100)", failures);

                RemoveBlockDirect(relicManager, luckyBlock, 2, 2);
            }
            finally
            {
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- 보물지도(10→15/침묵10) · 행운의 주화(100→125/침묵100): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        #endregion

        #region 2. 십자 블록 · 프랙탈 이웃 변화 갱신 검증

        private static void ValidateAdjacentRelics(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            report.AppendLine();
            report.AppendLine("=== 2. 십자 블록 · 프랙탈 이웃 변화 갱신 검증 ===");

            ValidateSingleAdjacentRelic(CrossSealPath, "CrossSeal", failures, report);
            ValidateSingleAdjacentRelic(FractalPath, "Fractal", failures, report);

            report.AppendLine($"- 종합: {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidateSingleAdjacentRelic(
            string assetPath,
            string label,
            List<string> failures,
            StringBuilder report)
        {
            int before = failures.Count;
            RelicData asset = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
            Check(asset != null, $"[{label}] 에셋 누락: {assetPath}", failures);
            if (asset == null) return;

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            RelicEffectController effectController = null;
            try
            {
                GameObject root = CreateTempObject($"AdjacentValidation_{label}", previewScene, cleanup);
                RelicManager relicManager = CreateTempRelicManager(root);
                PlayerHarness harness = CreatePlayerHarness(root, relicManager, cleanup);
                effectController = harness.EffectController;

                RelicData targetClone = CloneRelic(asset, 1, cleanup);
                targetClone.influenceZones = new List<InfluenceZone>();
                AdjacentRelicsStatEffect effect = targetClone.effectModules?
                    .Where(m => m != null && m.effects != null)
                    .SelectMany(m => m.effects)
                    .OfType<AdjacentRelicsStatEffect>()
                    .FirstOrDefault();

                Check(effect != null, $"[{label}] AdjacentRelicsStatEffect 누락", failures);
                if (effect == null) return;

                float baseDamage = harness.BaseData.rangedDamage;
                float perAdjacent = effect.bonusPerAdjacent;

                // 이웃 0개 상태에서 대상 장착
                RelicBlock targetBlock = PlaceBlockDirect(relicManager, targetClone, 2, 2);
                NotifyRelicStateChanged(relicManager);
                Check(targetClone.level == 1, $"[{label}] 초기 레벨 변경됨: {targetClone.level}", failures);
                CheckApprox(harness.PlayerManager.currentPlayerData.rangedDamage, baseDamage,
                    $"[{label}] 이웃 0일 때 공격력 불일치", failures);

                // 이웃 2개 배치 (상하좌우)
                RelicData neighborA = CreateDummyNeighborRelic("DummyNeighborA", cleanup);
                RelicData neighborB = CreateDummyNeighborRelic("DummyNeighborB", cleanup);
                RelicBlock blockA = PlaceBlockDirect(relicManager, neighborA, 1, 2);
                RelicBlock blockB = PlaceBlockDirect(relicManager, neighborB, 2, 3);
                NotifyRelicStateChanged(relicManager);

                Check(targetClone.level == 1, $"[{label}] 이웃 2 추가 후 자기 레벨이 바뀜: {targetClone.level}", failures);
                CheckApprox(harness.PlayerManager.currentPlayerData.rangedDamage, baseDamage * (1f + perAdjacent * 2f),
                    $"[{label}] 이웃 2일 때 공격력 불일치", failures);

                // 이웃 1개 제거 (2 -> 1)
                RemoveBlockDirect(relicManager, blockB, 2, 3);
                NotifyRelicStateChanged(relicManager);

                Check(targetClone.level == 1, $"[{label}] 이웃 1로 감소 후 자기 레벨이 바뀜: {targetClone.level}", failures);
                CheckApprox(harness.PlayerManager.currentPlayerData.rangedDamage, baseDamage * (1f + perAdjacent * 1f),
                    $"[{label}] 이웃 1일 때 공격력 불일치", failures);

                // 남은 이웃 제거 (1 -> 0)
                RemoveBlockDirect(relicManager, blockA, 1, 2);
                NotifyRelicStateChanged(relicManager);
                CheckApprox(harness.PlayerManager.currentPlayerData.rangedDamage, baseDamage,
                    $"[{label}] 이웃 0 복귀 시 공격력 불일치", failures);

                // 다시 이웃 1개 둔 상태에서 대상 유물 해제 -> 원래 값 복귀 + 구독 정리 확인
                blockA = PlaceBlockDirect(relicManager, neighborA, 1, 2);
                NotifyRelicStateChanged(relicManager);
                CheckApprox(harness.PlayerManager.currentPlayerData.rangedDamage, baseDamage * (1f + perAdjacent),
                    $"[{label}] 해제 전 이웃 1 공격력 불일치", failures);

                RemoveBlockDirect(relicManager, targetBlock, 2, 2);
                NotifyRelicStateChanged(relicManager);
                CheckApprox(harness.PlayerManager.currentPlayerData.rangedDamage, baseDamage,
                    $"[{label}] 대상 해제 후 원래 능력치 미복귀", failures);

                RelicManager remainingSub = GetField<RelicManager>(effect, "subscribedRelicManager");
                Check(remainingSub == null, $"[{label}] 해제 후 subscribedRelicManager 잔류", failures);

                Action stateChangedEvent = GetField<Action>(relicManager, "OnRelicStateChanged");
                bool stillSubscribed = stateChangedEvent != null &&
                    stateChangedEvent.GetInvocationList().Any(d => ReferenceEquals(d.Target, effect));
                Check(!stillSubscribed, $"[{label}] 해제 후 OnRelicStateChanged 구독 잔류", failures);

                RemoveBlockDirect(relicManager, blockA, 1, 2);
            }
            finally
            {
                if (effectController != null) InvokeMethod(effectController, "OnDestroy");
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- {label} (이웃 0→2→1→0·해제·구독 정리): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        #endregion

        #region 3. 심연의 눈 침묵 검증

        private static void ValidateShamanStaffAbyssEye(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            report.AppendLine();
            report.AppendLine("=== 3. 심연의 눈 장착 · 침묵 · 해제 검증 ===");

            RelicData eyeAsset = AssetDatabase.LoadAssetAtPath<RelicData>(EyeOfAbyssPath);
            WeaponData staffData = AssetDatabase.LoadAssetAtPath<WeaponData>(ShamanStaffDataPath);
            Check(eyeAsset != null, $"에셋 누락: {EyeOfAbyssPath}", failures);
            Check(staffData != null && staffData.weaponPrefab != null, $"무기 에셋/프리팹 누락: {ShamanStaffDataPath}", failures);
            if (eyeAsset == null || staffData == null || staffData.weaponPrefab == null)
            {
                report.AppendLine("FAIL: 심연의 눈 또는 주술사의 지팡이 에셋 누락");
                return;
            }

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            RelicEffectController effectController = null;
            try
            {
                GameObject root = CreateTempObject("ShamanStaffValidationRoot", previewScene, cleanup);
                RelicManager relicManager = CreateTempRelicManager(root);
                PlayerHarness harness = CreatePlayerHarness(root, relicManager, cleanup);
                effectController = harness.EffectController;

                GameObject staffObj = UnityEngine.Object.Instantiate(staffData.weaponPrefab.gameObject, root.transform);
                staffObj.hideFlags = HideFlags.HideAndDontSave;
                cleanup.Add(staffObj);

                ShamanStaff staff = staffObj.GetComponent<ShamanStaff>();
                Check(staff != null, "[ShamanStaff] 프리팹에 ShamanStaff 컴포넌트 없음", failures);
                if (staff == null) return;

                SetField(staff, "playerManager", harness.PlayerManager);
                staff.Initialize(staffData);

                GameObject defaultProj = GetField<GameObject>(staff, "defaultProjectilePrefab");
                GameObject abyssProj = GetField<GameObject>(staff, "abyssalFlamePrefab");
                Check(defaultProj != null && abyssProj != null && defaultProj != abyssProj,
                    "[ShamanStaff] 기본/심연 투사체 프리팹 설정 확인 필요", failures);

                // 미장착 상태: 비활성 + 기본 투사체
                InvokeMethod(staff, "CheckAbyssRelicAndSwapProjectile");
                Check(!(bool)InvokeMethod(staff, "HasAbyssRelic"), "[ShamanStaff] 미장착 시 HasAbyssRelic=true", failures);
                Check(GetField<GameObject>(staff, "currentProjectilePrefab") == defaultProj,
                    "[ShamanStaff] 미장착 시 기본 투사체 아님", failures);

                // 장착 상태: 활성 + 심연 투사체
                RelicData eyeClone = CloneRelic(eyeAsset, 1, cleanup);
                RelicBlock eyeBlock = PlaceBlockDirect(relicManager, eyeClone, 2, 2);
                NotifyRelicStateChanged(relicManager);
                InvokeMethod(staff, "CheckAbyssRelicAndSwapProjectile");
                Check((bool)InvokeMethod(staff, "HasAbyssRelic"), "[ShamanStaff] 장착 시 HasAbyssRelic=false", failures);
                Check(GetField<GameObject>(staff, "currentProjectilePrefab") == abyssProj,
                    "[ShamanStaff] 장착 시 심연 투사체로 전환되지 않음", failures);
                List<EquipmentTrait> activeTraits = staff.GetTraits();
                Check(activeTraits.Contains(EquipmentTrait.Curse) && activeTraits.Contains(EquipmentTrait.Fire),
                    "[ShamanStaff] 장착 시 Curse/Fire 특성 미부여", failures);

                // 침묵 상태: 비활성 + 기본 투사체 복귀
                eyeBlock.SetDisabled(true);
                NotifyRelicStateChanged(relicManager);
                InvokeMethod(staff, "CheckAbyssRelicAndSwapProjectile");
                Check(!(bool)InvokeMethod(staff, "HasAbyssRelic"), "[ShamanStaff] 침묵 시 HasAbyssRelic=true", failures);
                Check(GetField<GameObject>(staff, "currentProjectilePrefab") == defaultProj,
                    "[ShamanStaff] 침묵 시 기본 투사체로 복귀하지 않음", failures);

                // 침묵 해제: 다시 활성 + 심연 투사체 복귀
                eyeBlock.SetDisabled(false);
                NotifyRelicStateChanged(relicManager);
                InvokeMethod(staff, "CheckAbyssRelicAndSwapProjectile");
                Check((bool)InvokeMethod(staff, "HasAbyssRelic"), "[ShamanStaff] 침묵 해제 후 HasAbyssRelic=false", failures);
                Check(GetField<GameObject>(staff, "currentProjectilePrefab") == abyssProj,
                    "[ShamanStaff] 침묵 해제 후 심연 투사체로 복귀하지 않음", failures);

                // 장착 해제: 비활성 + 기본 투사체 복귀
                RemoveBlockDirect(relicManager, eyeBlock, 2, 2);
                NotifyRelicStateChanged(relicManager);
                InvokeMethod(staff, "CheckAbyssRelicAndSwapProjectile");
                Check(!(bool)InvokeMethod(staff, "HasAbyssRelic"), "[ShamanStaff] 해제 시 HasAbyssRelic=true", failures);
                Check(GetField<GameObject>(staff, "currentProjectilePrefab") == defaultProj,
                    "[ShamanStaff] 해제 시 기본 투사체로 복귀하지 않음", failures);
            }
            finally
            {
                if (effectController != null) InvokeMethod(effectController, "OnDestroy");
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- 심연의 눈 (장착 활성 · 침묵 비활성 · 침묵 해제 복귀 · 해제 비활성): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        #endregion

        #region 4. 쿨타임 유지 4종 검증

        private static void ValidateCooldownPersistence(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            report.AppendLine();
            report.AppendLine("=== 4. 쿨타임 유지 4종 검증 ===");

            ValidateDeathPreventionCooldown(failures, report);
            ValidateLowHealthHealCooldown(failures, report);
            ValidateLowManaRecoveryCooldown(failures, report);
            ValidatePeriodicDamageBlockCooldown(failures, report);

            report.AppendLine($"- 종합: {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidateDeathPreventionCooldown(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicData asset = AssetDatabase.LoadAssetAtPath<RelicData>(ImmortalSealPath);
            Check(asset != null, $"[ImmortalSeal] 에셋 누락: {ImmortalSealPath}", failures);
            if (asset == null) return;

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            PlayerHarness playerA = null;
            PlayerHarness playerB = null;
            int diedCount = 0;
            Action onDied = () => diedCount++;
            PlayerHealth.OnPlayerDied += onDied;

            try
            {
                GameObject rootA = CreateTempObject("ReviveValidationA", previewScene, cleanup);
                GameObject rootB = CreateTempObject("ReviveValidationB", previewScene, cleanup);
                playerA = CreatePlayerHarness(rootA, null, cleanup);
                playerB = CreatePlayerHarness(rootB, null, cleanup);

                RelicData clone = CloneRelic(asset, 1, cleanup);
                DeathPreventionReviveEffect effect = FindEffect<DeathPreventionReviveEffect>(clone);
                Check(effect != null, "[ImmortalSeal] DeathPreventionReviveEffect 누락", failures);
                if (effect == null) return;

                // 첫 장착 즉시 발동
                playerA.PlayerRelicManager.AddRelic(clone);
                diedCount = 0;
                playerA.PlayerHealth.TakeDamage(200f);
                Check(diedCount == 0 && playerA.PlayerHealth.IsInvulnerable,
                    "[ImmortalSeal] 첫 장착 시 치명 피해 방어 미발동", failures);

                // 해제 후 재장착 -> 쿨타임 중 재발동 없음
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerA.PlayerRelicManager.AddRelic(clone);
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                diedCount = 0;
                playerA.PlayerHealth.TakeDamage(200f);
                Check(diedCount == 1, "[ImmortalSeal] 해제·재장착 후 쿨타임 중 재발동됨", failures);

                // 레벨 변경 후에도 쿨타임 중 재발동 없음
                clone.level = 3;
                playerA.EffectController.ReevaluateAllConditions();
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                diedCount = 0;
                playerA.PlayerHealth.TakeDamage(200f);
                Check(diedCount == 1, "[ImmortalSeal] 레벨 변경 후 쿨타임 중 재발동됨", failures);

                // 침묵 후 해제에도 쿨타임 유지
                clone.isDisabled = true;
                playerA.EffectController.ReevaluateAllConditions();
                clone.isDisabled = false;
                playerA.EffectController.ReevaluateAllConditions();
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                diedCount = 0;
                playerA.PlayerHealth.TakeDamage(200f);
                Check(diedCount == 1, "[ImmortalSeal] 침묵·해제 후 쿨타임 중 재발동됨", failures);

                // 쿨타임 경과 후 발동
                SetField(effect, "lastReviveTime", Time.time - (effect.cooldownSeconds + 1f));
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                diedCount = 0;
                playerA.PlayerHealth.TakeDamage(200f);
                Check(diedCount == 0 && playerA.PlayerHealth.IsInvulnerable,
                    "[ImmortalSeal] 쿨타임 경과 후 재발동 실패", failures);

                // 새 플레이어 인스턴스(Player B)에서 즉시 발동
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerB.PlayerRelicManager.AddRelic(clone);
                diedCount = 0;
                playerB.PlayerHealth.TakeDamage(200f);
                Check(diedCount == 0 && playerB.PlayerHealth.IsInvulnerable,
                    "[ImmortalSeal] 새 플레이어 인스턴스에서 즉시 발동 실패", failures);
            }
            finally
            {
                PlayerHealth.OnPlayerDied -= onDied;
                if (playerA?.EffectController != null) InvokeMethod(playerA.EffectController, "OnDestroy");
                if (playerB?.EffectController != null) InvokeMethod(playerB.EffectController, "OnDestroy");
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- 불멸의 인장 (DeathPreventionReviveEffect): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidateLowHealthHealCooldown(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicData asset = AssetDatabase.LoadAssetAtPath<RelicData>(WindupKeyPath);
            Check(asset != null, $"[WindupKey] 에셋 누락: {WindupKeyPath}", failures);
            if (asset == null) return;

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            PlayerHarness playerA = null;
            PlayerHarness playerB = null;

            try
            {
                GameObject rootA = CreateTempObject("LowHpValidationA", previewScene, cleanup);
                GameObject rootB = CreateTempObject("LowHpValidationB", previewScene, cleanup);
                playerA = CreatePlayerHarness(rootA, null, cleanup);
                playerB = CreatePlayerHarness(rootB, null, cleanup);

                RelicData clone = CloneRelic(asset, 1, cleanup);
                LowHealthBurstHealEffect effect = FindEffect<LowHealthBurstHealEffect>(clone);
                Check(effect != null, "[WindupKey] LowHealthBurstHealEffect 누락", failures);
                if (effect == null) return;

                // 첫 장착 즉시 발동 (HP 100 -> 80 피해 -> 20 이하에서 회복 발동)
                playerA.PlayerRelicManager.AddRelic(clone);
                playerA.PlayerHealth.TakeDamage(80f);
                Check(playerA.PlayerHealth.CurrentHealth > 20.5f,
                    $"[WindupKey] 첫 장착 저체력 회복 미발동: hp={playerA.PlayerHealth.CurrentHealth}", failures);

                // 해제·재장착 후 쿨타임 중 재발동 없음
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerA.PlayerRelicManager.AddRelic(clone);
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                playerA.PlayerHealth.TakeDamage(80f);
                CheckApprox(playerA.PlayerHealth.CurrentHealth, 20f,
                    "[WindupKey] 해제·재장착 후 쿨타임 중 재발동됨", failures);

                // 레벨 변경 후에도 쿨타임 중 재발동 없음
                clone.level = 3;
                playerA.EffectController.ReevaluateAllConditions();
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                playerA.PlayerHealth.TakeDamage(80f);
                CheckApprox(playerA.PlayerHealth.CurrentHealth, 20f,
                    "[WindupKey] 레벨 변경 후 쿨타임 중 재발동됨", failures);

                // 쿨타임 경과 후 발동
                SetField(effect, "lastTriggerTime", Time.time - (effect.cooldownSeconds + 1f));
                ResetHealthForNextHit(playerA.PlayerHealth, 100f);
                playerA.PlayerHealth.TakeDamage(80f);
                Check(playerA.PlayerHealth.CurrentHealth > 20.5f,
                    $"[WindupKey] 쿨타임 경과 후 재발동 실패: hp={playerA.PlayerHealth.CurrentHealth}", failures);

                // 새 플레이어 인스턴스에서 즉시 발동
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerB.PlayerRelicManager.AddRelic(clone);
                playerB.PlayerHealth.TakeDamage(80f);
                Check(playerB.PlayerHealth.CurrentHealth > 20.5f,
                    $"[WindupKey] 새 플레이어 인스턴스에서 즉시 발동 실패: hp={playerB.PlayerHealth.CurrentHealth}", failures);
            }
            finally
            {
                if (playerA?.EffectController != null) InvokeMethod(playerA.EffectController, "OnDestroy");
                if (playerB?.EffectController != null) InvokeMethod(playerB.EffectController, "OnDestroy");
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- 태엽 (LowHealthBurstHealEffect): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidateLowManaRecoveryCooldown(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicData asset = AssetDatabase.LoadAssetAtPath<RelicData>(StarWhalePath);
            Check(asset != null, $"[StarWhale] 에셋 누락: {StarWhalePath}", failures);
            if (asset == null) return;

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            PlayerHarness playerA = null;
            PlayerHarness playerB = null;

            try
            {
                GameObject rootA = CreateTempObject("LowManaValidationA", previewScene, cleanup);
                GameObject rootB = CreateTempObject("LowManaValidationB", previewScene, cleanup);
                playerA = CreatePlayerHarness(rootA, null, cleanup);
                playerB = CreatePlayerHarness(rootB, null, cleanup);

                RelicData clone = CloneRelic(asset, 1, cleanup);
                LowManaBurstRecoveryEffect effect = FindEffect<LowManaBurstRecoveryEffect>(clone);
                Check(effect != null, "[StarWhale] LowManaBurstRecoveryEffect 누락", failures);
                if (effect == null) return;

                // 첫 장착 즉시 발동 (마나 100 -> 85 소모 -> 15에서 회복 발동)
                playerA.PlayerRelicManager.AddRelic(clone);
                playerA.SkillManager.TrySpendMana(85f);
                Check(playerA.SkillManager.CurrentMana > 15.5f,
                    $"[StarWhale] 첫 장착 저마나 회복 미발동: mana={playerA.SkillManager.CurrentMana}", failures);

                // 해제·재장착 후 쿨타임 중 재발동 없음
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerA.SkillManager.InitializeMana(100f, 0f);
                playerA.PlayerRelicManager.AddRelic(clone);
                playerA.SkillManager.TrySpendMana(85f);
                CheckApprox(playerA.SkillManager.CurrentMana, 15f,
                    "[StarWhale] 해제·재장착 후 쿨타임 중 재발동됨", failures);

                // 레벨 변경 후에도 쿨타임 중 재발동 없음 (현재 마나 15인 상태에서 ApplyEffect 즉시 검사 포함)
                clone.level = 3;
                playerA.EffectController.ReevaluateAllConditions();
                CheckApprox(playerA.SkillManager.CurrentMana, 15f,
                    "[StarWhale] 레벨 변경 후 쿨타임 중 재발동됨", failures);

                // 쿨타임 경과 후 발동
                SetField(effect, "lastTriggerTime", Time.time - (effect.cooldownSeconds + 1f));
                playerA.SkillManager.InitializeMana(100f, 0f);
                playerA.SkillManager.TrySpendMana(85f);
                Check(playerA.SkillManager.CurrentMana > 15.5f,
                    $"[StarWhale] 쿨타임 경과 후 재발동 실패: mana={playerA.SkillManager.CurrentMana}", failures);

                // 새 플레이어 인스턴스에서 즉시 발동
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerB.PlayerRelicManager.AddRelic(clone);
                playerB.SkillManager.TrySpendMana(85f);
                Check(playerB.SkillManager.CurrentMana > 15.5f,
                    $"[StarWhale] 새 플레이어 인스턴스에서 즉시 발동 실패: mana={playerB.SkillManager.CurrentMana}", failures);
            }
            finally
            {
                if (playerA?.EffectController != null) InvokeMethod(playerA.EffectController, "OnDestroy");
                if (playerB?.EffectController != null) InvokeMethod(playerB.EffectController, "OnDestroy");
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- 별고래 (LowManaBurstRecoveryEffect): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidatePeriodicDamageBlockCooldown(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicData asset = AssetDatabase.LoadAssetAtPath<RelicData>(FryingPanPath);
            Check(asset != null, $"[FryingPan] 에셋 누락: {FryingPanPath}", failures);
            if (asset == null) return;

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanup = new List<UnityEngine.Object>();
            PlayerHarness playerA = null;
            PlayerHarness playerB = null;

            try
            {
                GameObject rootA = CreateTempObject("DamageBlockValidationA", previewScene, cleanup);
                GameObject rootB = CreateTempObject("DamageBlockValidationB", previewScene, cleanup);
                playerA = CreatePlayerHarness(rootA, null, cleanup);
                playerB = CreatePlayerHarness(rootB, null, cleanup);

                RelicData clone = CloneRelic(asset, 1, cleanup);
                PeriodicDamageBlockEffect effect = FindEffect<PeriodicDamageBlockEffect>(clone);
                Check(effect != null, "[FryingPan] PeriodicDamageBlockEffect 누락", failures);
                if (effect == null) return;

                float lv1Cooldown = Mathf.Max(effect.minCooldownSeconds, effect.cooldownSeconds);
                int higherLevel = 5;
                float lv5Cooldown = Mathf.Max(
                    effect.minCooldownSeconds,
                    effect.cooldownSeconds - effect.cooldownReductionPerLevel * (higherLevel - 1));

                // 첫 장착 즉시 발동 (피해 10 무효화)
                playerA.PlayerRelicManager.AddRelic(clone);
                playerA.PlayerHealth.TakeDamage(10f);
                CheckApprox(playerA.PlayerHealth.CurrentHealth, 100f,
                    "[FryingPan] 첫 장착 피해 무효화 미발동", failures);

                // 해제·재장착 후 쿨타임 중 재발동 없음
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerA.PlayerRelicManager.AddRelic(clone);
                playerA.PlayerHealth.TakeDamage(10f);
                CheckApprox(playerA.PlayerHealth.CurrentHealth, 90f,
                    "[FryingPan] 해제·재장착 후 쿨타임 중 재발동됨", failures);

                // 레벨 변경(Lv1 -> Lv5) 후에도 아직 쿨타임 중이면 재발동 없음
                clone.level = higherLevel;
                playerA.EffectController.ReevaluateAllConditions();
                playerA.PlayerHealth.TakeDamage(10f);
                CheckApprox(playerA.PlayerHealth.CurrentHealth, 80f,
                    "[FryingPan] 레벨 변경 후 쿨타임 중 재발동됨", failures);

                // 유지된 발동 시각 기준으로 줄어든 쿨타임(lv5Cooldown < midElapsed < lv1Cooldown) 경과 시 발동
                float midElapsed = lv5Cooldown < lv1Cooldown
                    ? (lv5Cooldown + lv1Cooldown) * 0.5f
                    : lv5Cooldown + 0.5f;
                SetField(effect, "lastBlockTime", Time.time - midElapsed);
                playerA.PlayerHealth.TakeDamage(10f);
                CheckApprox(playerA.PlayerHealth.CurrentHealth, 80f,
                    "[FryingPan] 레벨 변경으로 줄어든 쿨타임 경과 후 발동 실패", failures);

                // 새 플레이어 인스턴스에서 즉시 발동
                playerA.PlayerRelicManager.RemoveRelic(0);
                playerB.PlayerRelicManager.AddRelic(clone);
                playerB.PlayerHealth.TakeDamage(10f);
                CheckApprox(playerB.PlayerHealth.CurrentHealth, 100f,
                    "[FryingPan] 새 플레이어 인스턴스에서 즉시 발동 실패", failures);
            }
            finally
            {
                if (playerA?.EffectController != null) InvokeMethod(playerA.EffectController, "OnDestroy");
                if (playerB?.EffectController != null) InvokeMethod(playerB.EffectController, "OnDestroy");
                CleanupTemp(cleanup, previewScene);
            }

            report.AppendLine($"- 프라이팬 (PeriodicDamageBlockEffect): {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        #endregion

        #region 5. 주사위 6종 설명 통일 검증

        private static void ValidateDiceDescriptions(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            report.AppendLine();
            report.AppendLine("=== 5. 주사위 6종 세트 이름 통일 검증 ===");

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            report.AppendLine(localization == null
                ? "- 현지화 테이블(Relics): 없음 (건너뜀)"
                : "- 현지화 테이블(Relics): 확인됨");

            foreach (DiceSpec spec in DiceSpecs)
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(spec.AssetPath);
                Check(relic != null, $"[{spec.AssetName}] 에셋 누락: {spec.AssetPath}", failures);
                if (relic == null) continue;

                string kr = relic.description_KR ?? string.Empty;
                string en = relic.description_EN ?? string.Empty;

                Check(!kr.Contains(OldDiceSetName),
                    $"[{spec.AssetName}] description_KR에 옛 이름 '{OldDiceSetName}' 잔존", failures);
                Check(CountOccurrences(kr, NewDiceSetLabel) == 1,
                    $"[{spec.AssetName}] description_KR 내 '{NewDiceSetLabel}' 횟수={CountOccurrences(kr, NewDiceSetLabel)} (기대 1)", failures);
                Check(kr == spec.ExpectedDescriptionKr,
                    $"[{spec.AssetName}] description_KR 문구 불일치: '{kr}'", failures);
                Check(en == spec.ExpectedDescriptionEn,
                    $"[{spec.AssetName}] description_EN 문구 변경됨: '{en}'", failures);

                if (localization != null && localization.StringTables != null)
                {
                    string descKey = LocalizationKeys.RelicDescription(relic.relicName);
                    foreach (StringTable table in localization.StringTables)
                    {
                        if (table == null) continue;
                        if (!table.LocaleIdentifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) continue;
                        StringTableEntry entry = table.GetEntry(descKey);
                        Check(entry != null && entry.Value == spec.ExpectedDescriptionKr,
                            $"[{spec.AssetName}] 한국어 현지화 설명 불일치", failures);
                    }
                }
            }

            report.AppendLine($"- Dice1~Dice6 설명 검증: {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        #endregion

        #region Helpers

        private sealed class PlayerHarness
        {
            public PlayerData BaseData;
            public PlayerManager PlayerManager;
            public PlayerHealth PlayerHealth;
            public PlayerSkillManager SkillManager;
            public PlayerRelicManager PlayerRelicManager;
            public RelicEffectController EffectController;
        }

        private static GameObject CreateTempObject(string name, Scene scene, List<UnityEngine.Object> cleanup)
        {
            GameObject go = new GameObject(name);
            go.hideFlags = HideFlags.HideAndDontSave;
            SceneManager.MoveGameObjectToScene(go, scene);
            cleanup.Add(go);
            return go;
        }

        private static RelicManager CreateTempRelicManager(GameObject root)
        {
            RelicManager relicManager = root.AddComponent<RelicManager>();
            InvokeMethod(relicManager, "Awake");
            return relicManager;
        }

        private static PlayerHarness CreatePlayerHarness(
            GameObject root,
            RelicManager relicManager,
            List<UnityEngine.Object> cleanup)
        {
            PlayerHealth playerHealth = root.AddComponent<PlayerHealth>();
            InvokeMethod(playerHealth, "Awake");

            PlayerSkillManager skillManager = root.AddComponent<PlayerSkillManager>();
            InvokeMethod(skillManager, "Awake");

            PlayerRelicManager playerRelicManager = root.AddComponent<PlayerRelicManager>();
            InvokeMethod(playerRelicManager, "Awake");

            PlayerManager playerManager = root.AddComponent<PlayerManager>();
            PlayerData baseData = ScriptableObject.CreateInstance<PlayerData>();
            baseData.hideFlags = HideFlags.HideAndDontSave;
            cleanup.Add(baseData);
            baseData.maxHealth = 100f;
            baseData.maxMana = 100f;
            baseData.manaRegenPerSecond = 0f;
            baseData.rangedDamage = 10f;
            baseData.rangedSpeed = 1f;
            baseData.moveSpeed = 5f;
            baseData.defense = 0f;
            baseData.dashSpeed = 10f;
            baseData.dashDuration = 0.2f;
            baseData.dashCooldown = 1f;
            baseData.critChance = 0f;
            baseData.critDamageMultiplier = 2f;
            baseData.skillDamageMultiplier = 1f;
            baseData.skillCooldownMultiplier = 1f;
            baseData.projectileSizeMultiplier = 1f;

            SetField(playerManager, "basePlayerData", baseData);
            playerManager.Construct(null, null, null, relicManager);
            playerManager.Initialize();
            if (playerManager.currentPlayerData != null)
            {
                playerManager.currentPlayerData.hideFlags = HideFlags.HideAndDontSave;
                cleanup.Add(playerManager.currentPlayerData);
            }

            InvokeMethod(playerRelicManager, "Start");

            RelicEffectController effectController = root.AddComponent<RelicEffectController>();
            effectController.Construct(relicManager);
            InvokeMethod(effectController, "Awake");
            InvokeMethod(effectController, "Start");

            return new PlayerHarness
            {
                BaseData = baseData,
                PlayerManager = playerManager,
                PlayerHealth = playerHealth,
                SkillManager = skillManager,
                PlayerRelicManager = playerRelicManager,
                EffectController = effectController
            };
        }

        private static RelicData CloneRelic(RelicData source, int level, List<UnityEngine.Object> cleanup)
        {
            RelicData clone = ScriptableObject.Instantiate(source);
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.level = level;
            clone.isDisabled = false;
            cleanup.Add(clone);
            return clone;
        }

        private static RelicData CreateDummyNeighborRelic(string name, List<UnityEngine.Object> cleanup)
        {
            RelicData dummy = ScriptableObject.CreateInstance<RelicData>();
            dummy.hideFlags = HideFlags.HideAndDontSave;
            dummy.name = name;
            dummy.relicName = name;
            dummy.level = 1;
            dummy.isDisabled = false;
            dummy.effectModules = new List<RelicEffectModule>();
            dummy.influenceZones = new List<InfluenceZone>();
            dummy.shape = new List<Vector2Int> { Vector2Int.zero };
            cleanup.Add(dummy);
            return dummy;
        }

        private static RelicBlock PlaceBlockDirect(RelicManager relicManager, RelicData data, int row, int col)
        {
            RelicBlock block = new RelicBlock(data, data.level);
            RelicGrid grid = GetField<RelicGrid>(relicManager, "logicGrid");
            Dictionary<string, Vector2Int> placed = GetField<Dictionary<string, Vector2Int>>(relicManager, "placedBlockPositions");
            grid.PlaceBlock(block, row, col);
            placed[block.BlockId] = new Vector2Int(col, row);
            return block;
        }

        private static void RemoveBlockDirect(RelicManager relicManager, RelicBlock block, int row, int col)
        {
            if (block == null) return;
            RelicGrid grid = GetField<RelicGrid>(relicManager, "logicGrid");
            Dictionary<string, Vector2Int> placed = GetField<Dictionary<string, Vector2Int>>(relicManager, "placedBlockPositions");
            grid.ClearBlockAt(row, col);
            placed.Remove(block.BlockId);
        }

        private static void NotifyRelicStateChanged(RelicManager relicManager)
        {
            Action handler = GetField<Action>(relicManager, "OnRelicStateChanged");
            handler?.Invoke();
        }

        private static void ResetHealthForNextHit(PlayerHealth health, float maxHealth)
        {
            SetField(health, "timedInvulnerableUntil", -Mathf.Infinity);
            health.InitializeHealth(maxHealth);
        }

        private static T FindEffect<T>(RelicData relic) where T : RelicEffectBase
        {
            if (relic == null || relic.effectModules == null) return null;
            foreach (RelicEffectModule module in relic.effectModules)
            {
                if (module?.effects == null) continue;
                foreach (RelicEffectBase effect in module.effects)
                {
                    if (effect is T typed) return typed;
                }
            }
            return null;
        }

        private static bool UpdateKoreanLocalizationDescription(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || collection.StringTables == null || relic == null) return false;
            string descKey = LocalizationKeys.RelicDescription(relic.relicName);
            bool dirty = false;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                if (!table.LocaleIdentifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) continue;
                StringTableEntry entry = table.GetEntry(descKey);
                if (entry == null)
                {
                    table.AddEntry(descKey, relic.description_KR ?? string.Empty);
                    EditorUtility.SetDirty(table);
                    dirty = true;
                }
                else if (entry.Value != relic.description_KR)
                {
                    entry.Value = relic.description_KR ?? string.Empty;
                    EditorUtility.SetDirty(table);
                    dirty = true;
                }
            }

            return dirty;
        }

        private static int CountOccurrences(string text, string pattern)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(pattern)) return 0;
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(pattern, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += pattern.Length;
            }
            return count;
        }

        private static void CleanupTemp(List<UnityEngine.Object> cleanup, Scene previewScene)
        {
            for (int i = cleanup.Count - 1; i >= 0; i--)
            {
                if (cleanup[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(cleanup[i]);
                }
            }
            cleanup.Clear();
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        private static void Check(bool condition, string message, List<string> failures)
        {
            if (!condition) failures.Add(message);
        }

        private static void CheckApprox(float actual, float expected, string label, List<string> failures)
        {
            if (Mathf.Abs(actual - expected) > FloatTolerance)
            {
                failures.Add($"{label}: 실제={actual:F4}, 기대={expected:F4}");
            }
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = FindField(target.GetType(), fieldName);
            if (field == null)
            {
                throw new MissingFieldException(target.GetType().FullName, fieldName);
            }
            field.SetValue(target, value);
        }

        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = FindField(target.GetType(), fieldName);
            if (field == null)
            {
                throw new MissingFieldException(target.GetType().FullName, fieldName);
            }
            return (T)field.GetValue(target);
        }

        private static FieldInfo FindField(Type type, string fieldName)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, flags);
                if (field != null) return field;
                type = type.BaseType;
            }
            return null;
        }

        private static object InvokeMethod(object target, string methodName, params object[] args)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type type = target.GetType();
            while (type != null)
            {
                MethodInfo method = type.GetMethod(methodName, flags);
                if (method != null) return method.Invoke(target, args);
                type = type.BaseType;
            }
            throw new MissingMethodException(target.GetType().FullName, methodName);
        }

        #endregion
    }
}
