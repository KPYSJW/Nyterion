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
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    /// <summary>근접 공용 유물 5종을 근접 무기 조건부 StatRelicEffect로 복원·활성화하고 검증합니다.</summary>
    [InitializeOnLoad]
    public static class MeleeCommonRelicSetup
    {
        public const string OutputDir = "output/melee-common-relics";
        private const string VersionMarker = "melee-common-v1";
        private const string SimpleStatsFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/SimpleStats";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        private const string WeaponFolder = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const float FloatTolerance = 0.0005f;

        private static readonly string[] MeleeWeaponAssetNames =
        {
            "BattleStaff",
            "Gauntlet",
            "GreatSword",
            "Hammer",
            "Hatchet",
            "Katana",
            "Spear",
            "TigerPaw",
            "TwinDagger",
            "Whip"
        };

        private static readonly string[] RangedWeaponAssetNames =
        {
            "Afterglow",
            "Outlaw",
            "WhiteWing"
        };

        private sealed class ModifierSpec
        {
            public readonly StatType Stat;
            public readonly float Value;
            public readonly float ValuePerLevel;
            public readonly bool IsPercentage;

            public ModifierSpec(StatType stat, float value, float valuePerLevel, bool isPercentage)
            {
                Stat = stat;
                Value = value;
                ValuePerLevel = valuePerLevel;
                IsPercentage = isPercentage;
            }

            public StatModifier ToStatModifier()
            {
                return new StatModifier
                {
                    stat = Stat,
                    value = Value,
                    valuePerLevel = ValuePerLevel,
                    isPercentage = IsPercentage
                };
            }
        }

        private sealed class RelicSpec
        {
            public readonly string AssetName;
            public readonly string ExpectedRelicName;
            public readonly string KoreanName;
            public readonly string EnglishName;
            public readonly Rarity ExpectedRarity;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly ModifierSpec[] Modifiers;

            public string AssetPath => $"{SimpleStatsFolder}/{AssetName}.asset";

            public RelicSpec(
                string assetName,
                string expectedRelicName,
                string koreanName,
                string englishName,
                Rarity expectedRarity,
                string descriptionKr,
                string descriptionEn,
                params ModifierSpec[] modifiers)
            {
                AssetName = assetName;
                ExpectedRelicName = expectedRelicName;
                KoreanName = koreanName;
                EnglishName = englishName;
                ExpectedRarity = expectedRarity;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                Modifiers = modifiers;
            }

            public List<StatModifier> CreateStatModifiers()
            {
                var list = new List<StatModifier>(Modifiers.Length);
                for (int i = 0; i < Modifiers.Length; i++)
                {
                    list.Add(Modifiers[i].ToStatModifier());
                }
                return list;
            }
        }

        private static readonly RelicSpec[] Specs =
        {
            new RelicSpec(
                "LeatherBracelet",
                "Leather Bracelet",
                "가죽 팔찌",
                "Leather Bracelet",
                Rarity.Common,
                "[근접 무기 장착 시]\n• 공격력 +5% (레벨당 +1%)",
                "[Melee Weapon Equipped]\n• Attack Damage +5% (+1% / Lv)",
                new ModifierSpec(StatType.RangedDamage, 0.05f, 0.01f, true)),
            new RelicSpec(
                "SharpClaw",
                "Sharp Claw",
                "날카로운 발톱",
                "Sharp Claw",
                Rarity.Common,
                "[근접 무기 장착 시]\n• 공격력 +3% (레벨당 +0.6%)\n• 공격 속도 +5% (레벨당 +1%)",
                "[Melee Weapon Equipped]\n• Attack Damage +3% (+0.6% / Lv)\n• Attack Speed +5% (+1% / Lv)",
                new ModifierSpec(StatType.RangedDamage, 0.03f, 0.006f, true),
                new ModifierSpec(StatType.RangedSpeed, 0.05f, 0.01f, true)),
            new RelicSpec(
                "Meteorite",
                "Package",
                "택배 상자",
                "Package",
                Rarity.Uncommon,
                "[근접 무기 장착 시]\n• 공격 속도 +10% (레벨당 +2.5%)",
                "[Melee Weapon Equipped]\n• Attack Speed +10% (+2.5% / Lv)",
                new ModifierSpec(StatType.RangedSpeed, 0.10f, 0.025f, true)),
            new RelicSpec(
                "LeadenWeight",
                "Leaden Weight",
                "무게추",
                "Leaden Weight",
                Rarity.Uncommon,
                "[근접 무기 장착 시]\n• 공격력 +16% (레벨당 +3.2%)\n• 이동 속도 -0.3",
                "[Melee Weapon Equipped]\n• Attack Damage +16% (+3.2% / Lv)\n• Move Speed -0.3",
                new ModifierSpec(StatType.RangedDamage, 0.16f, 0.032f, true),
                new ModifierSpec(StatType.MoveSpeed, -0.3f, 0f, false)),
            new RelicSpec(
                "WyvernEmblem",
                "Wyvern Emblem",
                "비룡의 문양",
                "Wyvern Emblem",
                Rarity.Rare,
                "[근접 무기 장착 시]\n• 공격 속도 +15% (레벨당 +3%)",
                "[Melee Weapon Equipped]\n• Attack Speed +15% (+3% / Lv)",
                new ModifierSpec(StatType.RangedSpeed, 0.15f, 0.03f, true))
        };

        static MeleeCommonRelicSetup()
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

        [MenuItem("Tools/Nytherion/Relics/Melee Common Relics/Apply")]
        public static void Apply()
        {
            Directory.CreateDirectory(OutputDir);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            if (database == null)
            {
                throw new InvalidOperationException("RelicDatabase.asset 누락: " + DatabasePath);
            }
            if (database.allRelics == null)
            {
                database.allRelics = new List<RelicData>();
            }

            StringTableCollection localizationCollection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            bool localizationDirty = false;
            bool databaseDirty = false;
            var updatedNames = new List<string>();

            foreach (RelicSpec spec in Specs)
            {
                SimpleStatRelicData relic = AssetDatabase.LoadAssetAtPath<SimpleStatRelicData>(spec.AssetPath);
                if (relic == null)
                {
                    throw new InvalidOperationException("유물 에셋 누락 또는 SimpleStatRelicData 아님: " + spec.AssetPath);
                }

                if (relic.relicName != spec.ExpectedRelicName)
                {
                    throw new InvalidOperationException(
                        $"유물 저장 ID 불일치: {spec.AssetPath} (실제={relic.relicName}, 기대={spec.ExpectedRelicName})");
                }

                if (relic.rarity != spec.ExpectedRarity)
                {
                    throw new InvalidOperationException(
                        $"유물 등급 불일치: {spec.AssetPath} (실제={relic.rarity}, 기대={spec.ExpectedRarity})");
                }

                // relicName, GUID, 아이콘, 등급, 영향 칸, preserveCustomInfluenceZones, 세트 소속은 유지합니다.
                relic.koreanName = spec.KoreanName;
                relic.englishName = spec.EnglishName;
                relic.description_KR = spec.DescriptionKr;
                relic.description_EN = spec.DescriptionEn;
                relic.isDisabled = false;
                relic.saveOnly = false;

                // OnEnable/InitializeSimpleStats가 조건 없는 모듈을 생성하거나 덮어쓰지 않도록 simpleStatModifiers를 비웁니다.
                relic.simpleStatModifiers = new List<StatModifier>();
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule
                    {
                        condition = new MeleeWeaponCondition(),
                        effects = new List<RelicEffectBase>
                        {
                            new StatRelicEffect
                            {
                                statModifiers = spec.CreateStatModifiers()
                            }
                        }
                    }
                };

                EditorUtility.SetDirty(relic);

                int existingCount = database.allRelics.Count(r => r == relic);
                if (existingCount == 0)
                {
                    database.allRelics.Add(relic);
                    databaseDirty = true;
                }
                else if (existingCount > 1)
                {
                    bool keptFirst = false;
                    database.allRelics.RemoveAll(r =>
                    {
                        if (r != relic) return false;
                        if (!keptFirst)
                        {
                            keptFirst = true;
                            return false;
                        }
                        return true;
                    });
                    databaseDirty = true;
                }

                if (localizationCollection != null && UpdateLocalizationEntries(localizationCollection, relic))
                {
                    localizationDirty = true;
                }

                updatedNames.Add($"{relic.name}({relic.koreanName})");
            }

            if (databaseDirty)
            {
                EditorUtility.SetDirty(database);
            }

            if (localizationDirty && localizationCollection != null && localizationCollection.SharedData != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            string localizationStatus = localizationCollection == null
                ? "건너뜀 (StringTableCollection 없음)"
                : "갱신 완료";

            var output = new StringBuilder();
            output.AppendLine(VersionMarker);
            output.AppendLine($"PASS: 근접 공용 유물 {updatedNames.Count}종 활성화·모듈 구성·가챠 풀 동기화 완료");
            output.AppendLine($"현지화: {localizationStatus}");
            output.AppendLine("적용 대상: " + string.Join(", ", updatedNames));

            File.WriteAllText(OutputDir + "/setup.txt", output.ToString());
            Debug.Log($"[MeleeCommonRelicSetup] 근접 공용 유물 {updatedNames.Count}종 적용 완료 (현지화: {localizationStatus})");
        }

        [MenuItem("Tools/Nytherion/Relics/Melee Common Relics/Validate")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            var failures = new List<string>();
            var report = new StringBuilder();

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            report.AppendLine(localization == null
                ? "현지화 테이블(Relics): 건너뜀 (StringTableCollection 없음)"
                : "현지화 테이블(Relics): 확인됨");

            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            Check(database != null, $"RelicDatabase.asset 누락: {DatabasePath}", failures);

            var gachaPools = new Dictionary<Rarity, GachaPoolSO>();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>($"{GachaPoolFolder}/{rarity}_Relic.asset");
                Check(pool != null, $"가챠 풀 누락: {rarity}_Relic.asset", failures);
                if (pool != null) gachaPools[rarity] = pool;
            }

            // 1. 5종 정적 데이터, 폐기 능력치 미사용, DB/가챠 풀, 재로드 안전성 검증
            report.AppendLine("=== 1. 근접 공용 유물 5종 데이터 검증 ===");
            int passedTargets = 0;
            var loadedRelics = new List<(RelicSpec Spec, SimpleStatRelicData Relic)>();

            foreach (RelicSpec spec in Specs)
            {
                int before = failures.Count;
                SimpleStatRelicData relic = AssetDatabase.LoadAssetAtPath<SimpleStatRelicData>(spec.AssetPath);
                if (relic == null)
                {
                    failures.Add($"[{spec.AssetName}] 에셋 누락 또는 SimpleStatRelicData 아님: {spec.AssetPath}");
                    report.AppendLine($"FAIL {spec.AssetName}: 로드 실패");
                    continue;
                }

                loadedRelics.Add((spec, relic));

                Check(relic.relicName == spec.ExpectedRelicName, $"[{spec.AssetName}] relicName={relic.relicName} (기대 {spec.ExpectedRelicName})", failures);
                Check(relic.koreanName == spec.KoreanName, $"[{spec.AssetName}] koreanName={relic.koreanName} (기대 {spec.KoreanName})", failures);
                Check(relic.EnglishName == spec.EnglishName, $"[{spec.AssetName}] EnglishName={relic.EnglishName} (기대 {spec.EnglishName})", failures);
                Check(!relic.isDisabled && !relic.saveOnly && relic.IsRuntimeAvailable, $"[{spec.AssetName}] 비활성 상태 (isDisabled={relic.isDisabled}, saveOnly={relic.saveOnly})", failures);
                Check(relic.rarity == spec.ExpectedRarity, $"[{spec.AssetName}] rarity={relic.rarity} (기대 {spec.ExpectedRarity})", failures);
                Check(relic.Image != null, $"[{spec.AssetName}] 아이콘(Image) 참조 누락", failures);
                Check(relic.description_KR == spec.DescriptionKr, $"[{spec.AssetName}] description_KR 불일치: '{relic.description_KR}'", failures);
                Check(relic.description_EN == spec.DescriptionEn, $"[{spec.AssetName}] description_EN 불일치: '{relic.description_EN}'", failures);

                // SimpleStatRelicData 안전성: simpleStatModifiers가 비어 있고 재초기화 후에도 모듈이 그대로인지 확인
                Check(relic.simpleStatModifiers == null || relic.simpleStatModifiers.Count == 0,
                    $"[{spec.AssetName}] simpleStatModifiers 비어있지 않음: count={relic.simpleStatModifiers?.Count ?? 0}", failures);

                Check(relic.effectModules != null && relic.effectModules.Count == 1,
                    $"[{spec.AssetName}] effectModules 수={relic.effectModules?.Count ?? 0} (기대 1)", failures);

                if (relic.effectModules != null && relic.effectModules.Count == 1)
                {
                    RelicEffectModule module = relic.effectModules[0];
                    Check(module != null && module.condition is MeleeWeaponCondition,
                        $"[{spec.AssetName}] 조건이 MeleeWeaponCondition이 아님: {module?.condition?.GetType().Name ?? "null"}", failures);
                    Check(module?.effects != null && module.effects.Count == 1 && module.effects[0] is StatRelicEffect,
                        $"[{spec.AssetName}] 효과가 단일 StatRelicEffect가 아님", failures);

                    StatRelicEffect statEffect = module?.effects != null && module.effects.Count == 1
                        ? module.effects[0] as StatRelicEffect
                        : null;
                    ValidateStatModifiers(statEffect?.statModifiers, spec.AssetName, spec.Modifiers, failures);
                }

                // 폐기 능력치 미사용 확인
                CheckNoRetiredStats(relic, spec.AssetName, failures);

                // 재로드(OnEnable / InitializeSimpleStats(true)) 시뮬레이션 검증
                SimpleStatRelicData reloadClone = ScriptableObject.Instantiate(relic);
                try
                {
                    reloadClone.hideFlags = HideFlags.HideAndDontSave;
                    reloadClone.InitializeSimpleStats(true);
                    Check(reloadClone.effectModules != null && reloadClone.effectModules.Count == 1,
                        $"[{spec.AssetName}] InitializeSimpleStats(true) 후 effectModules 수 변경됨: {reloadClone.effectModules?.Count ?? 0}", failures);
                    if (reloadClone.effectModules != null && reloadClone.effectModules.Count == 1)
                    {
                        Check(reloadClone.effectModules[0]?.condition is MeleeWeaponCondition,
                            $"[{spec.AssetName}] InitializeSimpleStats(true) 후 MeleeWeaponCondition 유실", failures);
                        StatRelicEffect cloneEffect = reloadClone.effectModules[0]?.effects?.OfType<StatRelicEffect>().FirstOrDefault();
                        ValidateStatModifiers(cloneEffect?.statModifiers, spec.AssetName + ".reload", spec.Modifiers, failures);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(reloadClone);
                }

                if (database != null && database.allRelics != null)
                {
                    int dbCount = database.allRelics.Count(r => r == relic);
                    Check(dbCount == 1, $"[{spec.AssetName}] RelicDatabase 등록 수={dbCount} (기대 1)", failures);
                }

                foreach (KeyValuePair<Rarity, GachaPoolSO> pair in gachaPools)
                {
                    int poolCount = pair.Value.items != null ? pair.Value.items.Count(i => i != null && i.item == relic) : 0;
                    int expectedCount = pair.Key == spec.ExpectedRarity ? 1 : 0;
                    Check(poolCount == expectedCount,
                        $"[{spec.AssetName}] {pair.Key}_Relic 가챠 풀 등록 수={poolCount} (기대 {expectedCount})", failures);
                }

                if (localization != null && localization.StringTables != null)
                {
                    string nameKey = LocalizationKeys.RelicName(relic.relicName);
                    string descKey = LocalizationKeys.RelicDescription(relic.relicName);
                    foreach (StringTable table in localization.StringTables)
                    {
                        if (table == null) continue;
                        string code = table.LocaleIdentifier.Code;
                        bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                        bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                        if (!isKo && !isEn) continue;

                        StringTableEntry nameEntry = table.GetEntry(nameKey);
                        StringTableEntry descEntry = table.GetEntry(descKey);
                        string expectedName = isKo ? spec.KoreanName : spec.EnglishName;
                        string expectedDesc = isKo ? spec.DescriptionKr : spec.DescriptionEn;
                        Check(nameEntry != null && nameEntry.Value == expectedName,
                            $"[{spec.AssetName}] 현지화 이름 불일치 ({code})", failures);
                        Check(descEntry != null && descEntry.Value == expectedDesc,
                            $"[{spec.AssetName}] 현지화 설명 불일치 ({code})", failures);
                    }
                }

                bool ok = failures.Count == before;
                if (ok) passedTargets++;
                report.AppendLine($"{(ok ? "PASS" : "FAIL")} {spec.AssetName} ({relic.koreanName}) | rarity={relic.rarity} | active={relic.IsRuntimeAvailable}");
            }

            // 2. 등급별 활성 유물 수 검증 (기대값: 58/52/85/60/15, 합 270)
            report.AppendLine();
            report.AppendLine("=== 2. 등급별 활성 유물 수 ===");
            var activeCounts = new Dictionary<Rarity, int>();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                activeCounts[rarity] = 0;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:RelicData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (IsActiveRelic(relic))
                {
                    activeCounts[relic.rarity]++;
                }
            }

            int totalActive = 0;
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                totalActive += activeCounts[rarity];
                report.AppendLine($"- {rarity}: {activeCounts[rarity]}");
            }
            report.AppendLine($"- 합계: {totalActive}");

            bool matchesBase =
                activeCounts[Rarity.Common] == 58 &&
                activeCounts[Rarity.Uncommon] == 52 &&
                activeCounts[Rarity.Rare] == 85 &&
                activeCounts[Rarity.Epic] == 60 &&
                activeCounts[Rarity.Legendary] == 15 &&
                totalActive == 270;

            bool matchesAfterAfterimage =
                activeCounts[Rarity.Common] == 58 &&
                activeCounts[Rarity.Uncommon] == 52 &&
                activeCounts[Rarity.Rare] == 85 &&
                activeCounts[Rarity.Epic] == 61 &&
                activeCounts[Rarity.Legendary] == 16 &&
                totalActive == 272;

            Check(matchesBase || matchesAfterAfterimage,
                $"등급별 활성 유물 수 불일치: 실제={activeCounts[Rarity.Common]}/{activeCounts[Rarity.Uncommon]}/{activeCounts[Rarity.Rare]}/{activeCounts[Rarity.Epic]}/{activeCounts[Rarity.Legendary]} (합 {totalActive}, 기대 58/52/85/60/15 또는 잔상 유물 포함 58/52/85/61/16)",
                failures);

            // 3. 조건 판정 및 실제 적용 검증 (PreviewScene + HideAndDontSave)
            report.AppendLine();
            report.AppendLine("=== 3. 조건 판정 및 실제 적용 검증 ===");
            ValidateRuntimeInPreviewScene(loadedRelics, failures, report);

            string localizationSummary = localization == null ? "현지화 건너뜀" : "현지화 일치";
            string summary = failures.Count == 0
                ? $"PASS: 전체 검증 통과 (유물 {passedTargets}/{Specs.Length}, 활성 {totalActive}/270, 조건·적용·해제 통과, {localizationSummary})"
                : $"FAIL: {failures.Count}건 실패 (유물 {passedTargets}/{Specs.Length} 통과)";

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
            Debug.Log("[MeleeCommonRelicSetup] " + summary);
        }

        private static void ValidateRuntimeInPreviewScene(
            List<(RelicSpec Spec, SimpleStatRelicData Relic)> loadedRelics,
            List<string> failures,
            StringBuilder report)
        {
            using var sceneCleanup = new EditorSceneCleanupScope();
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            var cleanupObjects = new List<UnityEngine.Object>();
            RelicEffectController effectController = null;

            try
            {
                GameObject root = new GameObject("MeleeCommonValidationRoot");
                root.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(root, previewScene);
                cleanupObjects.Add(root);

                GameObject weaponPointObj = new GameObject("WeaponPoint");
                weaponPointObj.hideFlags = HideFlags.HideAndDontSave;
                weaponPointObj.transform.SetParent(root.transform, false);

                GameObject meleeWeaponPointObj = new GameObject("MeleeWeaponPoint");
                meleeWeaponPointObj.hideFlags = HideFlags.HideAndDontSave;
                meleeWeaponPointObj.transform.SetParent(root.transform, false);

                PlayerCombat playerCombat = root.AddComponent<PlayerCombat>();
                SetField(playerCombat, "weaponPoint", weaponPointObj.transform);
                SetField(playerCombat, "meleeWeaponPoint", meleeWeaponPointObj.transform);
                InvokeMethod(playerCombat, "Awake");

                PlayerRelicManager playerRelicManager = root.AddComponent<PlayerRelicManager>();
                InvokeMethod(playerRelicManager, "Awake");

                PlayerManager playerManager = root.AddComponent<PlayerManager>();
                PlayerData baseData = ScriptableObject.CreateInstance<PlayerData>();
                baseData.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(baseData);
                baseData.maxHealth = 100f;
                baseData.maxMana = 100f;
                baseData.manaRegenPerSecond = 5f;
                baseData.rangedDamage = 10f;
                baseData.rangedSpeed = 1f;
                baseData.moveSpeed = 5f;
                baseData.dashSpeed = 10f;
                baseData.dashDuration = 0.2f;
                baseData.dashCooldown = 1f;
                baseData.critChance = 0f;
                baseData.critDamageMultiplier = 2f;
                baseData.skillDamageMultiplier = 1f;
                baseData.skillCooldownMultiplier = 1f;
                baseData.projectileSizeMultiplier = 1f;

                SetField(playerManager, "basePlayerData", baseData);
                playerManager.Initialize();
                if (playerManager.currentPlayerData != null)
                {
                    playerManager.currentPlayerData.hideFlags = HideFlags.HideAndDontSave;
                    cleanupObjects.Add(playerManager.currentPlayerData);
                }

                effectController = root.AddComponent<RelicEffectController>();
                InvokeMethod(effectController, "Awake");
                InvokeMethod(effectController, "Start");

                // 3-A. 조건 판정: 근접 6종 참, 원거리 3종 거짓, 맨손 거짓
                int beforeCond = failures.Count;
                var condition = new MeleeWeaponCondition();
                WeaponData firstMeleeWeapon = null;
                WeaponData firstRangedWeapon = null;

                foreach (string weaponName in MeleeWeaponAssetNames)
                {
                    string weaponPath = $"{WeaponFolder}/{weaponName}.asset";
                    WeaponData weaponData = AssetDatabase.LoadAssetAtPath<WeaponData>(weaponPath);
                    Check(weaponData != null && weaponData.weaponPrefab != null,
                        $"[Condition] 근접 무기 에셋/프리팹 누락: {weaponPath}", failures);
                    if (weaponData == null || weaponData.weaponPrefab == null) continue;
                    if (firstMeleeWeapon == null) firstMeleeWeapon = weaponData;

                    EquipWeaponSafe(playerCombat, weaponData);
                    Check(playerCombat.currentWeapon is ComboMeleeWeapon || playerCombat.currentWeapon is MeleeWeapon,
                        $"[Condition] {weaponName} 장착 결과 근접 무기 컴포넌트 아님: {playerCombat.currentWeapon?.GetType().Name ?? "null"}", failures);
                    Check(condition.IsConditionMet(playerManager, 1),
                        $"[Condition] 근접 무기 {weaponName} 장착 시 MeleeWeaponCondition=false (기대 true)", failures);
                }

                foreach (string weaponName in RangedWeaponAssetNames)
                {
                    string weaponPath = $"{WeaponFolder}/{weaponName}.asset";
                    WeaponData weaponData = AssetDatabase.LoadAssetAtPath<WeaponData>(weaponPath);
                    Check(weaponData != null && weaponData.weaponPrefab != null,
                        $"[Condition] 원거리 무기 에셋/프리팹 누락: {weaponPath}", failures);
                    if (weaponData == null || weaponData.weaponPrefab == null) continue;
                    if (firstRangedWeapon == null) firstRangedWeapon = weaponData;

                    EquipWeaponSafe(playerCombat, weaponData);
                    Check(!(playerCombat.currentWeapon is ComboMeleeWeapon) && !(playerCombat.currentWeapon is MeleeWeapon),
                        $"[Condition] {weaponName}이 근접 무기로 판별됨: {playerCombat.currentWeapon?.GetType().Name ?? "null"}", failures);
                    Check(!condition.IsConditionMet(playerManager, 1),
                        $"[Condition] 원거리 무기 {weaponName} 장착 시 MeleeWeaponCondition=true (기대 false)", failures);
                }

                EquipWeaponSafe(playerCombat, null);
                Check(playerCombat.currentWeapon == null, "[Condition] 맨손 해제 후 currentWeapon != null", failures);
                Check(!condition.IsConditionMet(playerManager, 1),
                    "[Condition] 맨손 상태에서 MeleeWeaponCondition=true (기대 false)", failures);

                report.AppendLine($"- 조건 판정 (근접 {MeleeWeaponAssetNames.Length}종 / 원거리 {RangedWeaponAssetNames.Length}종 / 맨손): {(failures.Count == beforeCond ? "PASS" : "FAIL")}");

                // 3-B. 실제 적용: 근접 장착 시 Lv1·Lv3 정확히 1회 적용, 원거리 교체·해제 시 잔류 없음
                if (firstMeleeWeapon == null || firstRangedWeapon == null)
                {
                    failures.Add("[Runtime] 테스트용 근접/원거리 무기를 찾지 못해 적용 검증을 수행할 수 없습니다.");
                    return;
                }

                foreach (var entry in loadedRelics)
                {
                    RelicSpec spec = entry.Spec;
                    int beforeRelic = failures.Count;
                    SimpleStatRelicData clone = ScriptableObject.Instantiate(entry.Relic);
                    clone.hideFlags = HideFlags.HideAndDontSave;

                    try
                    {
                        EquipWeaponSafe(playerCombat, firstMeleeWeapon);
                        clone.level = 1;
                        playerRelicManager.AddRelic(clone);

                        VerifyExpectedStats(playerManager, baseData, spec, 1, $"{spec.AssetName}.Lv1.Melee", failures);

                        clone.level = 3;
                        effectController.ReevaluateAllConditions();
                        VerifyExpectedStats(playerManager, baseData, spec, 3, $"{spec.AssetName}.Lv3.Melee", failures);

                        // 원거리 무기로 교체 시 OnWeaponEquipped 경로로 자동 해제되어 잔류가 없어야 함
                        EquipWeaponSafe(playerCombat, firstRangedWeapon);
                        VerifyBaselineStats(playerManager, baseData, $"{spec.AssetName}.SwapToRanged", failures);

                        // 다시 근접 무기로 교체 시 Lv3 재적용
                        EquipWeaponSafe(playerCombat, firstMeleeWeapon);
                        VerifyExpectedStats(playerManager, baseData, spec, 3, $"{spec.AssetName}.ReequipMelee.Lv3", failures);

                        // 무기 해제(맨손) 시 잔류 없음
                        EquipWeaponSafe(playerCombat, null);
                        VerifyBaselineStats(playerManager, baseData, $"{spec.AssetName}.UnequipWeapon", failures);

                        // 유물 해제 후 근접 재장착 시에도 잔류 없음
                        playerRelicManager.RemoveRelic(0);
                        EquipWeaponSafe(playerCombat, firstMeleeWeapon);
                        VerifyBaselineStats(playerManager, baseData, $"{spec.AssetName}.RemoveRelic", failures);
                    }
                    finally
                    {
                        while (playerRelicManager.equippedRelics.Count > 0)
                        {
                            playerRelicManager.RemoveRelic(0);
                        }
                        EquipWeaponSafe(playerCombat, null);
                        UnityEngine.Object.DestroyImmediate(clone);
                    }

                    report.AppendLine($"- 실제 적용 ({spec.AssetName} Lv1/Lv3·교체·해제): {(failures.Count == beforeRelic ? "PASS" : "FAIL")}");
                }
            }
            finally
            {
                if (effectController != null)
                {
                    InvokeMethod(effectController, "OnDestroy");
                }

                for (int i = cleanupObjects.Count - 1; i >= 0; i--)
                {
                    if (cleanupObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(cleanupObjects[i]);
                    }
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static void EquipWeaponSafe(PlayerCombat playerCombat, WeaponData weaponData)
        {
            // Edit Mode에서 PlayerCombat.EquipWeapon 내부 Destroy 호출 오류를 피하기 위해 기존 무기를 먼저 즉시 정리합니다.
            if (playerCombat.currentWeapon != null)
            {
                GameObject previousObj = playerCombat.currentWeapon.gameObject;
                playerCombat.currentWeapon = null;
                UnityEngine.Object.DestroyImmediate(previousObj);
            }

            if (weaponData == null)
            {
                playerCombat.EquipWeapon(null, null);
            }
            else
            {
                playerCombat.EquipWeapon(weaponData.weaponPrefab, weaponData);
                if (playerCombat.currentWeapon != null)
                {
                    playerCombat.currentWeapon.gameObject.hideFlags = HideFlags.HideAndDontSave;
                }
            }
        }

        private static void VerifyExpectedStats(
            PlayerManager playerManager,
            PlayerData baseData,
            RelicSpec spec,
            int level,
            string label,
            List<string> failures)
        {
            float dmgPct = 0f;
            float dmgFlat = 0f;
            float spdPct = 0f;
            float spdFlat = 0f;
            float movePct = 0f;
            float moveFlat = 0f;

            foreach (ModifierSpec mod in spec.Modifiers)
            {
                float val = mod.Value + mod.ValuePerLevel * Mathf.Max(0, level - 1);
                switch (mod.Stat)
                {
                    case StatType.RangedDamage:
                        if (mod.IsPercentage) dmgPct += val;
                        else dmgFlat += val;
                        break;
                    case StatType.RangedSpeed:
                        if (mod.IsPercentage) spdPct += val;
                        else spdFlat += val;
                        break;
                    case StatType.MoveSpeed:
                        if (mod.IsPercentage) movePct += val;
                        else moveFlat += val;
                        break;
                }
            }

            float expectedDamage = (baseData.rangedDamage + dmgFlat) * (1f + dmgPct);
            float expectedSpeed = (baseData.rangedSpeed + spdFlat) * (1f + spdPct);
            float expectedMove = (baseData.moveSpeed + moveFlat) * (1f + movePct);

            CheckApprox(playerManager.currentPlayerData.rangedDamage, expectedDamage, $"[{label}] rangedDamage", failures);
            CheckApprox(playerManager.currentPlayerData.rangedSpeed, expectedSpeed, $"[{label}] rangedSpeed", failures);
            CheckApprox(playerManager.currentPlayerData.moveSpeed, expectedMove, $"[{label}] moveSpeed", failures);
        }

        private static void VerifyBaselineStats(
            PlayerManager playerManager,
            PlayerData baseData,
            string label,
            List<string> failures)
        {
            CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage, $"[{label}] rangedDamage 잔류", failures);
            CheckApprox(playerManager.currentPlayerData.rangedSpeed, baseData.rangedSpeed, $"[{label}] rangedSpeed 잔류", failures);
            CheckApprox(playerManager.currentPlayerData.moveSpeed, baseData.moveSpeed, $"[{label}] moveSpeed 잔류", failures);
        }

        private static bool UpdateLocalizationEntries(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || collection.StringTables == null || relic == null) return false;
            string nameKey = LocalizationKeys.RelicName(relic.relicName);
            string descKey = LocalizationKeys.RelicDescription(relic.relicName);
            bool anyChanged = false;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                anyChanged |= UpsertEntry(table, nameKey, isKo ? relic.koreanName : relic.EnglishName);
                anyChanged |= UpsertEntry(table, descKey, isKo ? relic.description_KR : relic.description_EN);
            }

            return anyChanged;
        }

        private static bool UpsertEntry(StringTable table, string key, string value)
        {
            StringTableEntry existing = table.GetEntry(key);
            if (existing != null)
            {
                if (existing.Value == value) return false;
                existing.Value = value;
                EditorUtility.SetDirty(table);
                return true;
            }

            table.AddEntry(key, value);
            EditorUtility.SetDirty(table);
            return true;
        }

        private static void CheckNoRetiredStats(SimpleStatRelicData relic, string label, List<string> failures)
        {
            if (relic.simpleStatModifiers != null)
            {
                for (int i = 0; i < relic.simpleStatModifiers.Count; i++)
                {
                    StatModifier mod = relic.simpleStatModifiers[i];
                    if (mod != null && mod.stat.IsRetired())
                    {
                        failures.Add($"[{label}] simpleStatModifiers[{i}] 폐기 능력치 사용: {mod.stat}");
                    }
                }
            }

            if (relic.effectModules != null)
            {
                for (int m = 0; m < relic.effectModules.Count; m++)
                {
                    RelicEffectModule module = relic.effectModules[m];
                    if (module?.effects == null) continue;
                    for (int e = 0; e < module.effects.Count; e++)
                    {
                        if (module.effects[e] is StatRelicEffect statEffect && statEffect.statModifiers != null)
                        {
                            for (int s = 0; s < statEffect.statModifiers.Count; s++)
                            {
                                StatModifier mod = statEffect.statModifiers[s];
                                if (mod != null && mod.stat.IsRetired())
                                {
                                    failures.Add($"[{label}] effectModules[{m}].effects[{e}][{s}] 폐기 능력치 사용: {mod.stat}");
                                }
                            }
                        }
                    }
                }
            }
        }

        private static void ValidateStatModifiers(
            List<StatModifier> actual,
            string label,
            ModifierSpec[] expected,
            List<string> failures)
        {
            if (actual == null || actual.Count != expected.Length)
            {
                failures.Add($"[{label}] statModifiers 개수={actual?.Count ?? 0} (기대 {expected.Length})");
                return;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                StatModifier mod = actual[i];
                ModifierSpec exp = expected[i];
                if (mod == null)
                {
                    failures.Add($"[{label}][{i}] null");
                    continue;
                }
                Check(mod.stat == exp.Stat, $"[{label}][{i}] stat={mod.stat} (기대 {exp.Stat})", failures);
                CheckApprox(mod.value, exp.Value, $"[{label}][{i}] value", failures);
                CheckApprox(mod.valuePerLevel, exp.ValuePerLevel, $"[{label}][{i}] valuePerLevel", failures);
                Check(mod.isPercentage == exp.IsPercentage, $"[{label}][{i}] isPercentage={mod.isPercentage} (기대 {exp.IsPercentage})", failures);
            }
        }

        private static bool IsActiveRelic(RelicData relic)
        {
            if (relic == null || !relic.IsRuntimeAvailable) return false;
            if (relic.effectModules == null) return true;
            return !relic.effectModules.Any(module =>
                module != null && module.effects != null && module.effects.Any(effect =>
                    effect is GrantSkillEffect grant && grant.skillData != null && !grant.skillData.IsRuntimeAvailable));
        }

        private static void Check(bool condition, string message, List<string> failures)
        {
            if (!condition) failures.Add(message);
        }

        private static void CheckApprox(float actual, float expected, string label, List<string> failures)
        {
            if (Mathf.Abs(actual - expected) > FloatTolerance)
            {
                failures.Add($"{label}={actual:0.####} (기대 {expected:0.####})");
            }
        }

        private static void SetField(object target, string fieldName, object value)
        {
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
                type = type.BaseType;
            }
            throw new MissingFieldException(target.GetType().FullName, fieldName);
        }

        private static void InvokeMethod(object target, string methodName)
        {
            Type type = target.GetType();
            while (type != null)
            {
                MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (method != null)
                {
                    method.Invoke(target, null);
                    return;
                }
                type = type.BaseType;
            }
        }
    }
}
