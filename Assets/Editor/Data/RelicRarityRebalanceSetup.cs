using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Nytherion.Editor
{
    /// <summary>영웅 유물 10종과 택배 상자(Meteorite)를 고급(Uncommon) 등급으로 재조정하고 검증합니다. 현지화 테이블이 없으면 해당 단계만 건너뜁니다.</summary>
    [InitializeOnLoad]
    public static class RelicRarityRebalanceSetup
    {
        public const string OutputDir = "output/relic-rarity";
        private const string RelicRoot = "Assets/Nytherion/Data/ScriptableObjects/Relics/";
        private const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        private const float FloatTolerance = 0.0001f;

        private sealed class TargetSpec
        {
            public readonly string RelativePath;
            public readonly string ExpectedRelicName;
            public readonly bool ExpectedDisabled;
            public readonly string ExpectedDescriptionKr;
            public readonly string ExpectedDescriptionEn;
            public readonly Action<RelicData> ApplyStats;
            public readonly Action<RelicData, List<string>> ValidateStats;

            public TargetSpec(
                string relativePath,
                string expectedRelicName,
                bool expectedDisabled,
                string expectedDescriptionKr,
                string expectedDescriptionEn,
                Action<RelicData> applyStats = null,
                Action<RelicData, List<string>> validateStats = null)
            {
                RelativePath = relativePath;
                ExpectedRelicName = expectedRelicName;
                ExpectedDisabled = expectedDisabled;
                ExpectedDescriptionKr = expectedDescriptionKr;
                ExpectedDescriptionEn = expectedDescriptionEn;
                ApplyStats = applyStats;
                ValidateStats = validateStats;
            }
        }

        private static readonly TargetSpec[] Targets =
        {
            new TargetSpec(
                "CombatUtility/CouponPiece.asset",
                "CouponPiece",
                false,
                "[상점]\n• 상점 상품 가격 -15%",
                "[Shop]\n• Shop prices -15%"),
            new TargetSpec(
                "CombatUtility/GemPile.asset",
                "Gem Pile",
                false,
                "[골드 획득 시]\n• 10% 확률로 획득량 2배",
                "[On Gold Gain]\n• 10% chance to double Gold gained"),
            new TargetSpec(
                "CombatUtility/CycleRune.asset",
                "CycleRune",
                false,
                "[마탄 강화]\n• 적중 시 마나 +2 회복 (시전당 최대 6)",
                "[Magic Bolt]\n• Restore +2 Mana on hit (max 6 per cast)",
                null,
                (relic, failures) =>
                {
                    Check(relic.magicBolt.manaPerHit == 2, $"[CycleRune] magicBolt.manaPerHit={relic.magicBolt.manaPerHit} (기대 2)", failures);
                    Check(relic.magicBolt.manaPerCastCap == 6, $"[CycleRune] magicBolt.manaPerCastCap={relic.magicBolt.manaPerCastCap} (기대 6)", failures);
                }),
            new TargetSpec(
                "CombatUtility/WindupKey.asset",
                "WindupKey",
                false,
                "[체력 30% 이하 · 쿨타임 25초]\n• 최대 체력의 +25% 즉시 회복 (레벨당 +4%)",
                "[Below 30% Health · 25s CD]\n• Instantly restore +25% Max Health (+4% / Lv)",
                null,
                (relic, failures) =>
                {
                    LowHealthBurstHealEffect effect = FindEffect<LowHealthBurstHealEffect>(relic);
                    if (effect == null)
                    {
                        failures.Add("[WindupKey] LowHealthBurstHealEffect 누락");
                        return;
                    }
                    CheckApprox(effect.triggerHealthRatio, 0.30f, "[WindupKey] triggerHealthRatio", failures);
                    CheckApprox(effect.healMaxHealthRatio, 0.25f, "[WindupKey] healMaxHealthRatio", failures);
                    CheckApprox(effect.healMaxHealthRatioPerLevel, 0.04f, "[WindupKey] healMaxHealthRatioPerLevel", failures);
                    CheckApprox(effect.cooldownSeconds, 25f, "[WindupKey] cooldownSeconds", failures);
                }),
            new TargetSpec(
                "SkillRelics/Mandrake.asset",
                "Mandrake",
                false,
                "• 최대 체력 +40 (레벨당 +8)",
                "• Max Health +40 (+8 / Lv)",
                relic =>
                {
                    StatRelicEffect effect = RequireEffect<StatRelicEffect>(relic, "Mandrake");
                    effect.statModifiers = new List<StatModifier>
                    {
                        new StatModifier { stat = StatType.MaxHealth, value = 40f, valuePerLevel = 8f, isPercentage = false }
                    };
                },
                (relic, failures) =>
                {
                    ValidateStatModifiers(FindEffect<StatRelicEffect>(relic)?.statModifiers, "Mandrake.effectModules", failures,
                        (StatType.MaxHealth, 40f, 8f, false));
                }),
            new TargetSpec(
                "SimpleStats/GreenOnion.asset",
                "Green Onion",
                false,
                "• 모든 능력치 +5% (레벨당 +1%)",
                "• All Stats +5% (+1% / Lv)",
                relic =>
                {
                    SimpleStatRelicData simple = relic as SimpleStatRelicData;
                    if (simple == null) throw new InvalidOperationException("GreenOnion이 SimpleStatRelicData가 아닙니다.");
                    simple.simpleStatModifiers = new List<StatModifier>
                    {
                        new StatModifier { stat = StatType.All, value = 0.05f, valuePerLevel = 0.01f, isPercentage = true }
                    };
                    simple.InitializeSimpleStats(true);
                    StatRelicEffect effect = RequireEffect<StatRelicEffect>(simple, "GreenOnion");
                    effect.statModifiers = new List<StatModifier>
                    {
                        new StatModifier { stat = StatType.All, value = 0.05f, valuePerLevel = 0.01f, isPercentage = true }
                    };
                },
                (relic, failures) =>
                {
                    SimpleStatRelicData simple = relic as SimpleStatRelicData;
                    if (simple == null)
                    {
                        failures.Add("[GreenOnion] SimpleStatRelicData 아님");
                        return;
                    }
                    ValidateStatModifiers(simple.simpleStatModifiers, "GreenOnion.simpleStatModifiers", failures,
                        (StatType.All, 0.05f, 0.01f, true));
                    ValidateStatModifiers(FindEffect<StatRelicEffect>(simple)?.statModifiers, "GreenOnion.effectModules", failures,
                        (StatType.All, 0.05f, 0.01f, true));
                }),
            new TargetSpec(
                "CombatUtility/CrossSeal.asset",
                "CrossSeal",
                false,
                "[상하좌우 인접 유물당]\n• 모든 능력치 +1.5% (레벨당 +0.3%)",
                "[Per Adjacent Relic]\n• All Stats +1.5% (+0.3% / Lv)",
                relic =>
                {
                    AdjacentRelicsStatEffect effect = RequireEffect<AdjacentRelicsStatEffect>(relic, "CrossSeal");
                    effect.targetStat = StatType.All;
                    effect.bonusPerAdjacent = 0.015f;
                    effect.bonusPerAdjacentPerLevel = 0.003f;
                    effect.isPercentage = true;
                },
                (relic, failures) =>
                {
                    AdjacentRelicsStatEffect effect = FindEffect<AdjacentRelicsStatEffect>(relic);
                    if (effect == null)
                    {
                        failures.Add("[CrossSeal] AdjacentRelicsStatEffect 누락");
                        return;
                    }
                    Check(effect.targetStat == StatType.All, $"[CrossSeal] targetStat={effect.targetStat} (기대 All)", failures);
                    CheckApprox(effect.bonusPerAdjacent, 0.015f, "[CrossSeal] bonusPerAdjacent", failures);
                    CheckApprox(effect.bonusPerAdjacentPerLevel, 0.003f, "[CrossSeal] bonusPerAdjacentPerLevel", failures);
                    Check(effect.isPercentage, "[CrossSeal] isPercentage=false (기대 true)", failures);
                }),
            new TargetSpec(
                "Mana/DualResonator.asset",
                "DualResonator",
                false,
                "• 최대 마나 +20 (레벨당 +4)\n• 스킬 피해 +12% (레벨당 +2.4%)",
                "• Max Mana +20 (+4 / Lv)\n• Skill Damage +12% (+2.4% / Lv)",
                relic =>
                {
                    StatRelicEffect effect = RequireEffect<StatRelicEffect>(relic, "DualResonator");
                    effect.statModifiers = new List<StatModifier>
                    {
                        new StatModifier { stat = StatType.MaxMana, value = 20f, valuePerLevel = 4f, isPercentage = false },
                        new StatModifier { stat = StatType.SkillDamage, value = 0.12f, valuePerLevel = 0.024f, isPercentage = true }
                    };
                },
                (relic, failures) =>
                {
                    ValidateStatModifiers(FindEffect<StatRelicEffect>(relic)?.statModifiers, "DualResonator.effectModules", failures,
                        (StatType.MaxMana, 20f, 4f, false),
                        (StatType.SkillDamage, 0.12f, 0.024f, true));
                }),
            new TargetSpec(
                "Mana/TriCore.asset",
                "TriCore",
                false,
                "• 스킬 피해 +10% (레벨당 +1.7%)\n• 스킬 쿨타임 -5% (레벨당 -0.6%)",
                "• Skill Damage +10% (+1.7% / Lv)\n• Skill Cooldown -5% (-0.6% / Lv)",
                relic =>
                {
                    StatRelicEffect effect = RequireEffect<StatRelicEffect>(relic, "TriCore");
                    effect.statModifiers = new List<StatModifier>
                    {
                        new StatModifier { stat = StatType.SkillDamage, value = 0.10f, valuePerLevel = 0.017f, isPercentage = true },
                        new StatModifier { stat = StatType.SkillCooldown, value = -0.05f, valuePerLevel = -0.006f, isPercentage = true }
                    };
                },
                (relic, failures) =>
                {
                    ValidateStatModifiers(FindEffect<StatRelicEffect>(relic)?.statModifiers, "TriCore.effectModules", failures,
                        (StatType.SkillDamage, 0.10f, 0.017f, true),
                        (StatType.SkillCooldown, -0.05f, -0.006f, true));
                }),
            new TargetSpec(
                "Mana/StarWhale.asset",
                "StarWhale",
                false,
                "• 최대 마나 +25 (레벨당 +5)\n[마나 25% 이하 · 쿨타임 20초]\n• 최대 마나의 +20% 즉시 회복 (레벨당 +3.3%)",
                "• Max Mana +25 (+5 / Lv)\n[Below 25% Mana · 20s CD]\n• Instantly restore +20% Max Mana (+3.3% / Lv)",
                relic =>
                {
                    StatRelicEffect statEffect = RequireEffect<StatRelicEffect>(relic, "StarWhale");
                    statEffect.statModifiers = new List<StatModifier>
                    {
                        new StatModifier { stat = StatType.MaxMana, value = 25f, valuePerLevel = 5f, isPercentage = false }
                    };
                    LowManaBurstRecoveryEffect burstEffect = RequireEffect<LowManaBurstRecoveryEffect>(relic, "StarWhale");
                    burstEffect.triggerManaRatio = 0.25f;
                    burstEffect.restoreMaxManaRatio = 0.20f;
                    burstEffect.restoreMaxManaRatioPerLevel = 0.033f;
                    burstEffect.cooldownSeconds = 20f;
                },
                (relic, failures) =>
                {
                    ValidateStatModifiers(FindEffect<StatRelicEffect>(relic)?.statModifiers, "StarWhale.effectModules", failures,
                        (StatType.MaxMana, 25f, 5f, false));
                    LowManaBurstRecoveryEffect burstEffect = FindEffect<LowManaBurstRecoveryEffect>(relic);
                    if (burstEffect == null)
                    {
                        failures.Add("[StarWhale] LowManaBurstRecoveryEffect 누락");
                        return;
                    }
                    CheckApprox(burstEffect.triggerManaRatio, 0.25f, "[StarWhale] triggerManaRatio", failures);
                    CheckApprox(burstEffect.restoreMaxManaRatio, 0.20f, "[StarWhale] restoreMaxManaRatio", failures);
                    CheckApprox(burstEffect.restoreMaxManaRatioPerLevel, 0.033f, "[StarWhale] restoreMaxManaRatioPerLevel", failures);
                    CheckApprox(burstEffect.cooldownSeconds, 20f, "[StarWhale] cooldownSeconds", failures);
                }),
            new TargetSpec(
                "SimpleStats/Meteorite.asset",
                "Package",
                false,
                "[근접 무기 장착 시]\n• 공격 속도 +10% (레벨당 +2.5%)",
                "[Melee Weapon Equipped]\n• Attack Speed +10% (+2.5% / Lv)",
                null,
                (relic, failures) =>
                {
                    SimpleStatRelicData simple = relic as SimpleStatRelicData;
                    if (simple == null)
                    {
                        failures.Add("[Meteorite] SimpleStatRelicData 아님");
                        return;
                    }
                    Check(simple.simpleStatModifiers == null || simple.simpleStatModifiers.Count == 0,
                        $"[Meteorite] simpleStatModifiers 개수={simple.simpleStatModifiers?.Count ?? 0} (기대 0)", failures);
                    Check(simple.effectModules != null && simple.effectModules.Count == 1 &&
                          simple.effectModules[0]?.condition is MeleeWeaponCondition,
                        "[Meteorite] MeleeWeaponCondition 단일 모듈 누락", failures);
                    ValidateStatModifiers(FindEffect<StatRelicEffect>(simple)?.statModifiers, "Meteorite.effectModules", failures,
                        (StatType.RangedSpeed, 0.10f, 0.025f, true));
                })
        };

        static RelicRarityRebalanceSetup()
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
                    ApplyRebalance();
                }
                catch (Exception error)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/setup.txt", "FAIL: " + error);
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
                    File.WriteAllText(OutputDir + "/validation.txt", "FAIL: " + error);
                    Debug.LogException(error);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Relics/Rarity Rebalance/Apply")]
        public static void ApplyRebalance()
        {
            Directory.CreateDirectory(OutputDir);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            StringTableCollection localizationCollection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);

            var updatedNames = new List<string>();
            bool localizationDirty = false;

            foreach (TargetSpec spec in Targets)
            {
                string assetPath = RelicRoot + spec.RelativePath;
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
                if (relic == null)
                {
                    throw new InvalidOperationException("유물 에셋 누락: " + assetPath);
                }

                if (relic.relicName != spec.ExpectedRelicName)
                {
                    throw new InvalidOperationException($"유물 저장 ID 불일치: {assetPath} (실제={relic.relicName}, 기대={spec.ExpectedRelicName})");
                }

                relic.rarity = Rarity.Uncommon;
                relic.preserveCustomInfluenceZones = false;
                RelicInfluencePolicy.Normalize(relic);

                spec.ApplyStats?.Invoke(relic);

                relic.description_KR = spec.ExpectedDescriptionKr;
                relic.description_EN = spec.ExpectedDescriptionEn;

                EditorUtility.SetDirty(relic);

                if (localizationCollection != null && UpdateLocalizationDescription(localizationCollection, relic))
                {
                    localizationDirty = true;
                }

                updatedNames.Add(relic.name);
            }

            if (localizationDirty && localizationCollection != null && localizationCollection.SharedData != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            string localizationStatus = localizationCollection == null
                ? "현지화 테이블 없음 - 건너뜀"
                : "현지화 테이블 갱신 완료";

            File.WriteAllText(
                OutputDir + "/setup.txt",
                $"PASS: 유물 {updatedNames.Count}종 고급(Uncommon) 등급 재조정, 영향 칸·수치·설명·가챠 풀 반영 완료 ({localizationStatus})\n" +
                string.Join(", ", updatedNames));
            Debug.Log($"[RelicRarityRebalanceSetup] 유물 {updatedNames.Count}종 재조정 완료 ({localizationStatus})");
        }

        [MenuItem("Tools/Nytherion/Relics/Rarity Rebalance/Validate")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            var failures = new List<string>();
            var report = new StringBuilder();

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (localization == null)
            {
                report.AppendLine("현지화 테이블(Relics): 없음 - 건너뜀");
            }
            else
            {
                report.AppendLine("현지화 테이블(Relics): 확인됨");
            }

            var gachaPools = new Dictionary<Rarity, GachaPoolSO>();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>($"{GachaPoolFolder}/{rarity}_Relic.asset");
                Check(pool != null, $"가챠 풀 누락: {rarity}_Relic.asset", failures);
                if (pool != null) gachaPools[rarity] = pool;
            }

            IReadOnlyList<InfluenceZone> expectedZones = RelicInfluencePolicy.GetDefaultZones(Rarity.Uncommon);
            int passedTargets = 0;

            report.AppendLine("=== 대상 11종 검증 ===");
            foreach (TargetSpec spec in Targets)
            {
                int beforeFailures = failures.Count;
                string assetPath = RelicRoot + spec.RelativePath;
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
                if (relic == null)
                {
                    failures.Add($"[Asset] 누락: {assetPath}");
                    report.AppendLine($"FAIL {spec.RelativePath}: 에셋 누락");
                    continue;
                }

                Check(relic.relicName == spec.ExpectedRelicName, $"[{relic.name}] relicName={relic.relicName} (기대 {spec.ExpectedRelicName})", failures);
                Check(relic.rarity == Rarity.Uncommon, $"[{relic.name}] rarity={relic.rarity} (기대 Uncommon)", failures);
                Check(relic.isDisabled == spec.ExpectedDisabled, $"[{relic.name}] isDisabled={relic.isDisabled} (기대 {spec.ExpectedDisabled})", failures);
                Check(!relic.preserveCustomInfluenceZones, $"[{relic.name}] preserveCustomInfluenceZones=true (기대 false)", failures);
                ValidateInfluenceZones(relic, expectedZones, failures);

                spec.ValidateStats?.Invoke(relic, failures);

                Check(relic.description_KR == spec.ExpectedDescriptionKr,
                    $"[{relic.name}] description_KR 불일치: '{relic.description_KR}' (기대 '{spec.ExpectedDescriptionKr}')", failures);
                Check(relic.description_EN == spec.ExpectedDescriptionEn,
                    $"[{relic.name}] description_EN 불일치: '{relic.description_EN}' (기대 '{spec.ExpectedDescriptionEn}')", failures);

                if (localization != null && localization.StringTables != null)
                {
                    string descKey = LocalizationKeys.RelicDescription(relic.relicName);
                    foreach (StringTable table in localization.StringTables)
                    {
                        if (table == null) continue;
                        string code = table.LocaleIdentifier.Code;
                        bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                        bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                        if (!isKo && !isEn) continue;

                        StringTableEntry entry = table.GetEntry(descKey);
                        string expected = isKo ? spec.ExpectedDescriptionKr : spec.ExpectedDescriptionEn;
                        if (entry == null)
                        {
                            failures.Add($"[{relic.name}] 현지화 설명 키 누락 ({code}): {descKey}");
                        }
                        else if (entry.Value != expected)
                        {
                            failures.Add($"[{relic.name}] 현지화 설명 불일치 ({code}): '{entry.Value}' (기대 '{expected}')");
                        }
                    }
                }

                foreach (KeyValuePair<Rarity, GachaPoolSO> pair in gachaPools)
                {
                    int count = pair.Value.items != null ? pair.Value.items.Count(i => i != null && i.item == relic) : 0;
                    int expectedCount = !spec.ExpectedDisabled && pair.Key == Rarity.Uncommon ? 1 : 0;
                    Check(count == expectedCount,
                        $"[{relic.name}] {pair.Key}_Relic 가챠 풀 등록 수={count} (기대 {expectedCount})", failures);
                }

                bool targetOk = failures.Count == beforeFailures;
                if (targetOk) passedTargets++;
                report.AppendLine($"{(targetOk ? "PASS" : "FAIL")} {relic.name} ({relic.koreanName}) | rarity={relic.rarity} | isDisabled={relic.isDisabled} | preserveCustom={relic.preserveCustomInfluenceZones} | zones={relic.influenceZones?.Count ?? 0}");
            }

            report.AppendLine();
            report.AppendLine("=== 등급별 활성 유물 수 ===");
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

            bool matchesBeforeWildOutlaw =
                activeCounts[Rarity.Common] == 56 &&
                activeCounts[Rarity.Uncommon] == 47 &&
                activeCounts[Rarity.Rare] == 80 &&
                activeCounts[Rarity.Epic] == 59 &&
                activeCounts[Rarity.Legendary] == 15;

            bool matchesAfterWildOutlaw =
                activeCounts[Rarity.Common] == 56 &&
                activeCounts[Rarity.Uncommon] == 50 &&
                activeCounts[Rarity.Rare] == 84 &&
                activeCounts[Rarity.Epic] == 60 &&
                activeCounts[Rarity.Legendary] == 15;

            bool matchesAfterMeleeCommon =
                activeCounts[Rarity.Common] == 58 &&
                activeCounts[Rarity.Uncommon] == 52 &&
                activeCounts[Rarity.Rare] == 85 &&
                activeCounts[Rarity.Epic] == 60 &&
                activeCounts[Rarity.Legendary] == 15;

            bool matchesAfterAfterimage =
                activeCounts[Rarity.Common] == 58 &&
                activeCounts[Rarity.Uncommon] == 52 &&
                activeCounts[Rarity.Rare] == 85 &&
                activeCounts[Rarity.Epic] == 61 &&
                activeCounts[Rarity.Legendary] == 16;

            if (matchesBeforeWildOutlaw)
            {
                report.AppendLine("기대 활성 수 일치 (무법자 유물 에셋 생성 전 기준: 56 / 47 / 80 / 59 / 15)");
            }
            else if (matchesAfterWildOutlaw)
            {
                report.AppendLine("기대 활성 수 일치 (무법자 유물 에셋 생성 후 기준: 56 / 50 / 84 / 60 / 15)");
            }
            else if (matchesAfterMeleeCommon)
            {
                report.AppendLine("기대 활성 수 일치 (근접 공용 유물 5종 활성화 후 기준: 58 / 52 / 85 / 60 / 15)");
            }
            else if (matchesAfterAfterimage)
            {
                report.AppendLine("기대 활성 수 일치 (잔상 세트 신규 유물 2종 추가 후 기준: 58 / 52 / 85 / 61 / 16)");
            }
            else
            {
                failures.Add(
                    $"등급별 활성 유물 수 불일치: 실제={activeCounts[Rarity.Common]}/{activeCounts[Rarity.Uncommon]}/{activeCounts[Rarity.Rare]}/{activeCounts[Rarity.Epic]}/{activeCounts[Rarity.Legendary]} " +
                    "(기대 전: 56/47/80/59/15, 무법자 후: 56/50/84/60/15, 근접 공용 후: 58/52/85/60/15, 잔상 후: 58/52/85/61/16)");
            }

            string localizationSummary = localization == null ? "현지화 건너뜀(테이블 없음)" : "현지화 일치";
            string summary = failures.Count == 0
                ? $"PASS: 전체 검증 통과 (대상 {passedTargets}/{Targets.Length}, 가챠 풀·등급 분포 일치, {localizationSummary})"
                : $"FAIL: {failures.Count}건 실패 (대상 {passedTargets}/{Targets.Length} 통과)";

            var fullOutput = new StringBuilder();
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
            Debug.Log("[RelicRarityRebalanceSetup] " + summary);
        }

        private static bool UpdateLocalizationDescription(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || collection.StringTables == null || relic == null) return false;
            string descKey = LocalizationKeys.RelicDescription(relic.relicName);
            bool anyChanged = false;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                string value = isKo ? relic.description_KR : relic.description_EN;
                StringTableEntry existing = table.GetEntry(descKey);
                if (existing != null)
                {
                    if (existing.Value != value)
                    {
                        existing.Value = value;
                        EditorUtility.SetDirty(table);
                        anyChanged = true;
                    }
                }
                else
                {
                    table.AddEntry(descKey, value);
                    EditorUtility.SetDirty(table);
                    anyChanged = true;
                }
            }

            return anyChanged;
        }

        private static bool IsActiveRelic(RelicData relic)
        {
            if (relic == null || !relic.IsRuntimeAvailable) return false;
            if (relic.effectModules == null) return true;
            return !relic.effectModules.Any(module =>
                module != null && module.effects != null && module.effects.Any(effect =>
                    effect is GrantSkillEffect grant && grant.skillData != null && !grant.skillData.IsRuntimeAvailable));
        }

        private static T FindEffect<T>(RelicData relic) where T : RelicEffectBase
        {
            if (relic?.effectModules == null) return null;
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

        private static T RequireEffect<T>(RelicData relic, string label) where T : RelicEffectBase
        {
            T effect = FindEffect<T>(relic);
            if (effect == null)
            {
                throw new InvalidOperationException($"[{label}] {typeof(T).Name} 모듈을 찾지 못했습니다.");
            }
            return effect;
        }

        private static void ValidateStatModifiers(
            List<StatModifier> actual,
            string label,
            List<string> failures,
            params (StatType stat, float value, float perLevel, bool isPercentage)[] expected)
        {
            if (actual == null || actual.Count != expected.Length)
            {
                failures.Add($"[{label}] statModifiers 개수={actual?.Count ?? 0} (기대 {expected.Length})");
                return;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                StatModifier mod = actual[i];
                var exp = expected[i];
                if (mod == null)
                {
                    failures.Add($"[{label}][{i}] null");
                    continue;
                }
                Check(mod.stat == exp.stat, $"[{label}][{i}] stat={mod.stat} (기대 {exp.stat})", failures);
                CheckApprox(mod.value, exp.value, $"[{label}][{i}] value", failures);
                CheckApprox(mod.valuePerLevel, exp.perLevel, $"[{label}][{i}] valuePerLevel", failures);
                Check(mod.isPercentage == exp.isPercentage, $"[{label}][{i}] isPercentage={mod.isPercentage} (기대 {exp.isPercentage})", failures);
            }
        }

        private static void ValidateInfluenceZones(RelicData relic, IReadOnlyList<InfluenceZone> expected, List<string> failures)
        {
            if (relic.influenceZones == null || relic.influenceZones.Count != expected.Count)
            {
                failures.Add($"[{relic.name}] influenceZones 수={relic.influenceZones?.Count ?? 0} (기대 {expected.Count})");
                return;
            }

            for (int i = 0; i < expected.Count; i++)
            {
                InfluenceZone actual = relic.influenceZones[i];
                InfluenceZone exp = expected[i];
                if (actual == null ||
                    actual.offset != exp.offset ||
                    actual.type != exp.type ||
                    actual.GetLevelAmount() != exp.levelAmount)
                {
                    failures.Add($"[{relic.name}] influenceZones[{i}] 불일치: actual=({actual?.offset}, {actual?.type}, {actual?.levelAmount}), expected=({exp.offset}, {exp.type}, {exp.levelAmount})");
                }
            }
        }

        private static void Check(bool condition, string message, List<string> failures)
        {
            if (!condition) failures.Add(message);
        }

        private static void CheckApprox(float actual, float expected, string label, List<string> failures)
        {
            if (Mathf.Abs(actual - expected) > FloatTolerance)
            {
                failures.Add($"{label}={actual} (기대 {expected})");
            }
        }
    }
}
