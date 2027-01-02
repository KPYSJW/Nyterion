using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Weapons;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    /// <summary>
    /// 모든 활성 무기의 공격 템포(개별 지정 근접 5종 및 공용 등급 간격 배율)와 중복 적용 방지,
    /// 원본 에셋 무변경, 무기별 초당 타격 및 DPS 전/후 표, 근접 6종 및 그믐 pace 하한을 검증합니다.
    /// </summary>
    [InitializeOnLoad]
    public static class AttackTempoValidation
    {
        private const string VersionHeader = "attack-tempo-v2";
        private const string OutputDir = "output/attack-tempo";
        private const string RequestPath = OutputDir + "/validate.request";
        private const string OutputPath = OutputDir + "/validation.txt";
        private const string WeaponsRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const float FloatTolerance = 0.0005f;
        private const float TargetHitsTolerance = 0.01f;
        private const float ExpectedDpsTolerance = 0.2f;
        private const float MeleePaceFloor = 0.5f;
        private const int ExpectedMeleeComboCount = 10;

        private static readonly Rarity[] AllRarities =
        {
            Rarity.Common,
            Rarity.Uncommon,
            Rarity.Rare,
            Rarity.Epic,
            Rarity.Legendary
        };

        private struct CustomMeleeExpectation
        {
            public string assetName;
            public float[] targetHitsPerSec;
            public float commonDps;
            public float legendaryDps;
        }

        private static readonly CustomMeleeExpectation[] CustomMeleeExpectations =
        {
            new CustomMeleeExpectation { assetName = "TwinDagger",  targetHitsPerSec = new[] { 4.00f, 4.25f,  4.50f, 4.75f,  5.00f }, commonDps = 23.5f, legendaryDps = 73.3f },
            new CustomMeleeExpectation { assetName = "BattleStaff", targetHitsPerSec = new[] { 1.50f, 1.675f, 1.85f, 2.025f, 2.20f }, commonDps = 21.4f, legendaryDps = 78.5f },
            new CustomMeleeExpectation { assetName = "Hammer",      targetHitsPerSec = new[] { 1.00f, 1.075f, 1.15f, 1.225f, 1.30f }, commonDps = 27.6f, legendaryDps = 89.7f },
            new CustomMeleeExpectation { assetName = "Hatchet",     targetHitsPerSec = new[] { 1.70f, 1.875f, 2.05f, 2.225f, 2.40f }, commonDps = 27.2f, legendaryDps = 96.0f },
            new CustomMeleeExpectation { assetName = "Spear",       targetHitsPerSec = new[] { 1.60f, 1.70f,  1.80f, 1.90f,  2.00f }, commonDps = 25.7f, legendaryDps = 80.4f },
            new CustomMeleeExpectation { assetName = "Whip",        targetHitsPerSec = new[] { 3.49f, 3.70f,  3.91f, 4.12f,  4.33f }, commonDps = 25.1f, legendaryDps = 77.9f },
            new CustomMeleeExpectation { assetName = "Katana",      targetHitsPerSec = new[] { 1.83f, 1.94f,  2.05f, 2.17f,  2.29f }, commonDps = 26.4f, legendaryDps = 82.4f },
            new CustomMeleeExpectation { assetName = "Gauntlet",    targetHitsPerSec = new[] { 5.29f, 5.61f,  5.93f, 6.25f,  6.57f }, commonDps = 25.1f, legendaryDps = 78.1f },
            new CustomMeleeExpectation { assetName = "TigerPaw",    targetHitsPerSec = new[] { 5.29f, 5.61f,  5.93f, 6.25f,  6.57f }, commonDps = 25.1f, legendaryDps = 78.1f }
        };

        private struct WeaponSnapshot
        {
            public WeaponData asset;
            public float damage;
            public float cooldown;
            public int baseValue;
            public Rarity rarity;
            public Sprite weaponSprite;
            public Sprite icon;
            public bool hasAppliedRarityStats;
            public float[] customCooldownMultipliers;
        }

        private struct TempoMetrics
        {
            public float hitsPerSec;
            public float dps;
            public float pace;
            public bool hasPace;
        }

        static AttackTempoValidation()
        {
            EditorApplication.update += Update;
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (!File.Exists(RequestPath))
            {
                return;
            }

            File.Delete(RequestPath);
            try
            {
                RunValidation();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(OutputPath, VersionHeader + "\nFAIL: " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Validation/Attack Tempo Validation")]
        public static void RunValidationMenu()
        {
            RunValidation();
        }

        public static void RunValidation()
        {
            Directory.CreateDirectory(OutputDir);

            List<WeaponData> allWeapons = LoadAllWeaponAssets();
            List<WeaponData> activeWeapons = allWeapons.Where(w => w != null && w.IsRuntimeAvailable).ToList();
            List<WeaponSnapshot> snapshots = CaptureSnapshots(allWeapons);

            List<string> failures = new List<string>();
            List<string> passes = new List<string>();
            List<string> tableLines = new List<string>();
            List<string> minimalChangeNotes = new List<string>();

            if (activeWeapons.Count == 0)
            {
                failures.Add("활성 무기 에셋을 찾지 못했습니다.");
            }

            // 1. 모든 활성 무기 x 5등급의 damage 무변경 및 cooldown 배율(근접 5종 개별 + 나머지 공용) 검증
            VerifyAllWeaponsAndRarities(activeWeapons, failures, passes);

            // 2. 근접 5종 x 5등급 목표 초당 타격 일치 검증
            VerifyCustomMeleeTargetHits(activeWeapons, failures, passes);

            // 3. 중복 적용 방지 (반복 적용, 오르내리기, 복제 후 재적용, 저장·불러오기 상당 경로)
            VerifyNoDuplicateAccumulation(activeWeapons, failures, passes);

            // 4. 원본 에셋 무변경 검증
            VerifyOriginalAssetsUnchanged(snapshots, failures, passes);

            // 5. 무기별 초당 타격 및 DPS 전/후 표 + 근접 6종 기대값 검증
            BuildBeforeAfterTable(activeWeapons, tableLines, minimalChangeNotes, failures, passes);

            // 6. 근접 콤보 6종(ComboMeleeWeapon) 전 등급 pace 하한(0.5) 미도달 검증
            VerifyMeleePaceFloor(activeWeapons, failures, passes);

            // 7. 그믐(WaningMoonWeapon) 전 등급 pace 하한(0.5) 별도 검증
            VerifyWaningMoonPaceFloor(activeWeapons, failures, passes);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(VersionHeader);
            sb.AppendLine(failures.Count == 0 ? "STATUS: PASS" : $"STATUS: FAIL ({failures.Count}건)");
            sb.AppendLine($"ACTIVE_WEAPONS: {activeWeapons.Count}");
            sb.AppendLine();

            sb.AppendLine("=== 검증 요약 ===");
            foreach (string pass in passes)
            {
                sb.AppendLine("PASS " + pass);
            }
            foreach (string fail in failures)
            {
                sb.AppendLine("FAIL " + fail);
            }
            sb.AppendLine();

            sb.AppendLine("=== 속도가 거의 줄지 않는 무기 ===");
            if (minimalChangeNotes.Count == 0)
            {
                sb.AppendLine("(없음)");
            }
            else
            {
                foreach (string note in minimalChangeNotes)
                {
                    sb.AppendLine("- " + note);
                }
            }
            sb.AppendLine();

            sb.AppendLine("=== 무기별 초당 타격 및 DPS 전/후 표 (유물·치명타 없음, 전탄 적중 기준) ===");
            sb.AppendLine("무기 | 구분 | 등급 | 이전 타격/초 -> 새 타격/초 (변화율) | 이전 DPS -> 새 DPS | 비고");
            foreach (string line in tableLines)
            {
                sb.AppendLine(line);
            }

            File.WriteAllText(OutputPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[AttackTempoValidation] 완료: {(failures.Count == 0 ? "PASS" : "FAIL")} -> {OutputPath}");
        }

        private static List<WeaponData> LoadAllWeaponAssets()
        {
            string[] guids = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot });
            List<WeaponData> weapons = new List<WeaponData>(guids.Length);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                WeaponData weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
                if (weapon != null)
                {
                    weapons.Add(weapon);
                }
            }

            weapons.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
            return weapons;
        }

        private static List<WeaponSnapshot> CaptureSnapshots(List<WeaponData> weapons)
        {
            List<WeaponSnapshot> snapshots = new List<WeaponSnapshot>(weapons.Count);
            foreach (WeaponData weapon in weapons)
            {
                float[] copiedMults = weapon.rarityCooldownMultipliers != null
                    ? (float[])weapon.rarityCooldownMultipliers.Clone()
                    : null;
                snapshots.Add(new WeaponSnapshot
                {
                    asset = weapon,
                    damage = weapon.damage,
                    cooldown = weapon.cooldown,
                    baseValue = weapon.baseValue,
                    rarity = weapon.rarity,
                    weaponSprite = weapon.weaponSprite,
                    icon = weapon.icon,
                    hasAppliedRarityStats = weapon.HasAppliedRarityStats,
                    customCooldownMultipliers = copiedMults
                });
            }

            return snapshots;
        }

        private static bool TryGetCustomMeleeExpectation(string assetName, out CustomMeleeExpectation expectation)
        {
            for (int i = 0; i < CustomMeleeExpectations.Length; i++)
            {
                if (CustomMeleeExpectations[i].assetName == assetName)
                {
                    expectation = CustomMeleeExpectations[i];
                    return true;
                }
            }

            expectation = default;
            return false;
        }

        private static float ExpectedDamageMultiplier(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return 1.0f;
                case Rarity.Uncommon: return 1.2f;
                case Rarity.Rare: return 1.5f;
                case Rarity.Epic: return 1.95f;
                case Rarity.Legendary: return 2.5f;
                default: return 1.0f;
            }
        }

        private static float OldCooldownMultiplier(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return 1.00f;
                case Rarity.Uncommon: return 0.92f;
                case Rarity.Rare: return 0.85f;
                case Rarity.Epic: return 0.78f;
                case Rarity.Legendary: return 0.70f;
                default: return 1.00f;
            }
        }

        private static float ExpectedSharedCooldownMultiplier(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return 1.15f;
                case Rarity.Uncommon: return 1.10f;
                case Rarity.Rare: return 1.07f;
                case Rarity.Epic: return 1.02f;
                case Rarity.Legendary: return 0.98f;
                default: return 1.15f;
            }
        }

        private static float ResolveExpectedCooldownMultiplier(WeaponData asset, Rarity effectiveRarity)
        {
            return TryGetCustomMeleeExpectation(asset.name, out _)
                ? asset.ResolveCooldownMultiplier(effectiveRarity)
                : ExpectedSharedCooldownMultiplier(effectiveRarity);
        }

        private static void VerifyAllWeaponsAndRarities(List<WeaponData> activeWeapons, List<string> failures, List<string> passes)
        {
            int checkedPairs = 0;
            int customCount = 0;
            int sharedCount = 0;
            int failBefore = failures.Count;

            foreach (WeaponData asset in activeWeapons)
            {
                bool isCustomMelee = TryGetCustomMeleeExpectation(asset.name, out _);
                if (isCustomMelee)
                {
                    customCount++;
                    if (!asset.HasCustomRarityCooldownMultipliers())
                    {
                        failures.Add($"[개별 배율] {asset.name}: rarityCooldownMultipliers 5개가 유효하게 설정되지 않았습니다.");
                    }
                }
                else
                {
                    sharedCount++;
                    if (asset.HasCustomRarityCooldownMultipliers())
                    {
                        failures.Add($"[공용 배율] {asset.name}: 공용 대상 무기에 개별 rarityCooldownMultipliers가 설정돼 있습니다.");
                    }
                }

                foreach (Rarity targetRarity in AllRarities)
                {
                    Rarity expectedRarity = asset.ClampRarity(targetRarity);
                    float expectedDamage = asset.damage * ExpectedDamageMultiplier(expectedRarity);
                    float expectedCooldown = asset.cooldown * ResolveExpectedCooldownMultiplier(asset, expectedRarity);

                    WeaponData clone = UnityEngine.Object.Instantiate(asset);
                    try
                    {
                        clone.ApplyRarityStats(targetRarity);
                        checkedPairs++;

                        if (clone.rarity != expectedRarity)
                        {
                            failures.Add($"[등급 표] {asset.name}({targetRarity}): rarity 불일치 (actual={clone.rarity}, expected={expectedRarity})");
                        }

                        if (Mathf.Abs(clone.damage - expectedDamage) > FloatTolerance)
                        {
                            failures.Add($"[등급 표] {asset.name}({targetRarity}): damage 불일치 (actual={clone.damage:F4}, expected={expectedDamage:F4})");
                        }

                        if (Mathf.Abs(clone.cooldown - expectedCooldown) > FloatTolerance)
                        {
                            failures.Add($"[등급 표] {asset.name}({targetRarity}): cooldown 불일치 (actual={clone.cooldown:F4}, expected={expectedCooldown:F4})");
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(clone);
                    }
                }
            }

            if (failures.Count == failBefore)
            {
                passes.Add($"활성 무기 x 5등급 공식 일치: 개별 근접 {customCount}종 + 공용(대검 포함) {sharedCount}종 총 {checkedPairs}건의 damage 유지 및 cooldown 배율 확인");
            }
        }

        private static void VerifyCustomMeleeTargetHits(List<WeaponData> activeWeapons, List<string> failures, List<string> passes)
        {
            int failBefore = failures.Count;
            int checkedCount = 0;

            foreach (CustomMeleeExpectation spec in CustomMeleeExpectations)
            {
                WeaponData asset = activeWeapons.FirstOrDefault(w => w.name == spec.assetName);
                if (asset == null)
                {
                    failures.Add($"[근접 5종 목표] 활성 무기에서 {spec.assetName}을 찾지 못했습니다.");
                    continue;
                }

                if (!TryGetComboMelee(asset.weaponPrefab, out _))
                {
                    failures.Add($"[근접 5종 목표] {spec.assetName} 프리팹에 ComboMeleeWeapon 컴포넌트가 없습니다.");
                    continue;
                }

                for (int i = 0; i < AllRarities.Length; i++)
                {
                    Rarity r = AllRarities[i];
                    WeaponData clone = UnityEngine.Object.Instantiate(asset);
                    try
                    {
                        clone.ApplyRarityStats(r);
                        TempoMetrics metrics = EvaluateWeaponMetrics(asset, asset.weaponPrefab, clone.damage, clone.cooldown, out _);
                        checkedCount++;

                        // 최소 등급보다 낮은 등급은 최소 등급으로 올라가므로 그 등급의 목표와 비교합니다.
                        float targetHits = spec.targetHitsPerSec[Mathf.Max(i, (int)asset.minimumRarity)];
                        if (Mathf.Abs(metrics.hitsPerSec - targetHits) > TargetHitsTolerance)
                        {
                            failures.Add($"[근접 5종 목표] {spec.assetName}({r}): hits/s={metrics.hitsPerSec:F3}, expected={targetHits:F3} (±{TargetHitsTolerance:F2})");
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(clone);
                    }
                }
            }

            if (failures.Count == failBefore)
            {
                passes.Add($"근접 5종 x 5등급 목표 초당 타격 일치: {checkedCount}건 모두 오차 ±{TargetHitsTolerance:F2} 이내 확인");
            }
        }

        private static void VerifyNoDuplicateAccumulation(List<WeaponData> activeWeapons, List<string> failures, List<string> passes)
        {
            int failBefore = failures.Count;
            Rarity[] upDownSequence =
            {
                Rarity.Common, Rarity.Legendary, Rarity.Rare, Rarity.Common,
                Rarity.Epic, Rarity.Uncommon, Rarity.Legendary, Rarity.Common
            };

            foreach (WeaponData asset in activeWeapons)
            {
                Rarity commonClamped = asset.ClampRarity(Rarity.Common);
                Rarity legendaryClamped = asset.ClampRarity(Rarity.Legendary);
                float expectedCommonDmg = asset.damage * ExpectedDamageMultiplier(commonClamped);
                float expectedCommonCd = asset.cooldown * ResolveExpectedCooldownMultiplier(asset, commonClamped);
                float expectedLegendaryDmg = asset.damage * ExpectedDamageMultiplier(legendaryClamped);
                float expectedLegendaryCd = asset.cooldown * ResolveExpectedCooldownMultiplier(asset, legendaryClamped);

                // (a) 같은 등급 3회 반복 적용 + (b) 오르내리기
                WeaponData repeatClone = UnityEngine.Object.Instantiate(asset);
                try
                {
                    for (int i = 0; i < 3; i++) repeatClone.ApplyRarityStats(Rarity.Common);
                    CheckDamageCooldown(asset.name, "Common 3회 반복", repeatClone, expectedCommonDmg, expectedCommonCd, failures);

                    for (int i = 0; i < 3; i++) repeatClone.ApplyRarityStats(Rarity.Legendary);
                    CheckDamageCooldown(asset.name, "Legendary 3회 반복", repeatClone, expectedLegendaryDmg, expectedLegendaryCd, failures);

                    foreach (Rarity step in upDownSequence)
                    {
                        repeatClone.ApplyRarityStats(step);
                    }
                    CheckDamageCooldown(asset.name, "등급 오르내리기 후 Common", repeatClone, expectedCommonDmg, expectedCommonCd, failures);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(repeatClone);
                }

                // (c) 복제 후 재적용 (Common 복제 -> 재적용, Legendary 복제 -> 재적용/하향)
                WeaponData firstClone = UnityEngine.Object.Instantiate(asset);
                WeaponData secondClone = null;
                WeaponData thirdClone = null;
                try
                {
                    firstClone.ApplyRarityStats(Rarity.Common);
                    secondClone = UnityEngine.Object.Instantiate(firstClone);
                    if (secondClone.rarity != commonClamped)
                    {
                        failures.Add($"[복제 유지] {asset.name}: Common 적용 후 복제본 rarity 유실 ({secondClone.rarity})");
                    }
                    secondClone.ApplyRarityStats(Rarity.Common);
                    CheckDamageCooldown(asset.name, "Common 복제 후 재적용", secondClone, expectedCommonDmg, expectedCommonCd, failures);

                    secondClone.ApplyRarityStats(Rarity.Legendary);
                    CheckDamageCooldown(asset.name, "Common 복제 후 Legendary 적용", secondClone, expectedLegendaryDmg, expectedLegendaryCd, failures);

                    thirdClone = UnityEngine.Object.Instantiate(secondClone);
                    if (thirdClone.rarity != legendaryClamped)
                    {
                        failures.Add($"[복제 유지] {asset.name}: Legendary 적용 후 복제본 rarity 유실 ({thirdClone.rarity})");
                    }
                    thirdClone.ApplyRarityStats(Rarity.Legendary);
                    CheckDamageCooldown(asset.name, "Legendary 복제 후 재적용", thirdClone, expectedLegendaryDmg, expectedLegendaryCd, failures);

                    thirdClone.ApplyRarityStats(Rarity.Common);
                    CheckDamageCooldown(asset.name, "Legendary 복제 후 Common 복귀", thirdClone, expectedCommonDmg, expectedCommonCd, failures);

                    if (asset is ShotgunWeaponData shotgunAsset && thirdClone is ShotgunWeaponData shotgunThird)
                    {
                        ShotgunWeaponData referenceShotgun = UnityEngine.Object.Instantiate(shotgunAsset);
                        try
                        {
                            referenceShotgun.ApplyRarityStats(Rarity.Common);
                            if (Mathf.Abs(shotgunThird.range - referenceShotgun.range) > FloatTolerance ||
                                Mathf.Abs(shotgunThird.coneHalfAngle - referenceShotgun.coneHalfAngle) > FloatTolerance)
                            {
                                failures.Add($"[복제 누적] {asset.name}: 산탄총 range/coneHalfAngle 누적 (range={shotgunThird.range:F3} vs {referenceShotgun.range:F3})");
                            }
                        }
                        finally
                        {
                            UnityEngine.Object.DestroyImmediate(referenceShotgun);
                        }
                    }

                    // (d) 저장·불러오기 상당 경로 (savedRarity만 보존해 원본에서 다시 Instantiate 후 적용)
                    Rarity savedRarity = secondClone.rarity;
                    WeaponData reloaded = UnityEngine.Object.Instantiate(asset);
                    try
                    {
                        reloaded.ApplyRarityStats(savedRarity);
                        CheckDamageCooldown(asset.name, "저장·불러오기 상당 경로", reloaded, expectedLegendaryDmg, expectedLegendaryCd, failures);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(reloaded);
                    }
                }
                finally
                {
                    if (thirdClone != null) UnityEngine.Object.DestroyImmediate(thirdClone);
                    if (secondClone != null) UnityEngine.Object.DestroyImmediate(secondClone);
                    UnityEngine.Object.DestroyImmediate(firstClone);
                }
            }

            if (failures.Count == failBefore)
            {
                passes.Add($"중복 적용 방지: {activeWeapons.Count}종 반복 적용·오르내리기·복제 후 재적용·저장·불러오기 상당 경로에서 누적 0건 확인");
            }
        }

        private static void CheckDamageCooldown(
            string weaponName,
            string label,
            WeaponData instance,
            float expectedDamage,
            float expectedCooldown,
            List<string> failures)
        {
            if (Mathf.Abs(instance.damage - expectedDamage) > FloatTolerance ||
                Mathf.Abs(instance.cooldown - expectedCooldown) > FloatTolerance)
            {
                failures.Add($"[중복 적용] {weaponName} ({label}): dmg={instance.damage:F4}/{expectedDamage:F4}, cd={instance.cooldown:F4}/{expectedCooldown:F4}");
            }
        }

        private static void VerifyOriginalAssetsUnchanged(List<WeaponSnapshot> snapshots, List<string> failures, List<string> passes)
        {
            int failBefore = failures.Count;
            foreach (WeaponSnapshot snap in snapshots)
            {
                WeaponData asset = snap.asset;
                if (asset == null) continue;

                bool multsChanged = !AreFloatArraysEqual(asset.rarityCooldownMultipliers, snap.customCooldownMultipliers);
                if (Mathf.Abs(asset.damage - snap.damage) > FloatTolerance ||
                    Mathf.Abs(asset.cooldown - snap.cooldown) > FloatTolerance ||
                    asset.baseValue != snap.baseValue ||
                    asset.rarity != snap.rarity ||
                    asset.weaponSprite != snap.weaponSprite ||
                    asset.icon != snap.icon ||
                    asset.HasAppliedRarityStats != snap.hasAppliedRarityStats ||
                    asset.HasAppliedRarityStats ||
                    multsChanged)
                {
                    failures.Add($"[원본 무변경] {asset.name}: 원본 에셋 값이 변경되었거나 HasAppliedRarityStats={asset.HasAppliedRarityStats}");
                }
            }

            if (failures.Count == failBefore)
            {
                passes.Add($"원본 에셋 무변경: 전체 무기 에셋 {snapshots.Count}개의 damage/cooldown/baseValue/rarity/외형/개별배율/플래그 유지 확인");
            }
        }

        private static bool AreFloatArraysEqual(float[] a, float[] b)
        {
            if (a == null && b == null) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (Mathf.Abs(a[i] - b[i]) > 0.00001f) return false;
            }
            return true;
        }

        private static void BuildBeforeAfterTable(
            List<WeaponData> activeWeapons,
            List<string> tableLines,
            List<string> minimalChangeNotes,
            List<string> failures,
            List<string> passes)
        {
            int failBefore = failures.Count;

            foreach (WeaponData asset in activeWeapons)
            {
                Rarity[] raritiesToShow = asset.minimumRarity >= Rarity.Legendary
                    ? new[] { Rarity.Legendary }
                    : new[] { Rarity.Common, Rarity.Legendary };

                WeaponBase prefab = asset.weaponPrefab;
                if (prefab is ObliterationWeapon && asset is ObliterationWeaponData obData)
                {
                    AppendObliterationRows(asset, obData, raritiesToShow, tableLines, minimalChangeNotes);
                    continue;
                }

                if (prefab is ChargeableRangedWeapon chargeablePrefab)
                {
                    AppendChargeableRows(asset, chargeablePrefab, raritiesToShow, tableLines, minimalChangeNotes);
                    continue;
                }

                foreach (Rarity r in raritiesToShow)
                {
                    float dmg = asset.damage * ExpectedDamageMultiplier(r);
                    float oldCd = asset.cooldown * OldCooldownMultiplier(r);
                    float newMult = asset.ResolveCooldownMultiplier(r);
                    float newCd = asset.cooldown * newMult;

                    TempoMetrics before = EvaluateWeaponMetrics(asset, prefab, dmg, oldCd, out string category);
                    TempoMetrics after = EvaluateWeaponMetrics(asset, prefab, dmg, newCd, out _);

                    float changePct = before.hitsPerSec > 0f
                        ? (after.hitsPerSec - before.hitsPerSec) / before.hitsPerSec * 100f
                        : 0f;
                    float pureCooldownPct = (OldCooldownMultiplier(r) / newMult - 1f) * 100f;

                    string note = asset.HasCustomRarityCooldownMultipliers() ? "개별배율" : string.Empty;
                    if (!asset.HasCustomRarityCooldownMultipliers() && Mathf.Abs(changePct) < Mathf.Abs(pureCooldownPct) * 0.7f)
                    {
                        note = "속도 변화 적음";
                        if (r == Rarity.Legendary)
                        {
                            minimalChangeNotes.Add($"{asset.name} ({category}): 전설 타격/초 변화 {changePct:F1}% (순수 쿨타임 기준 {pureCooldownPct:F1}%)");
                        }
                    }

                    if (after.hasPace)
                    {
                        note = string.IsNullOrEmpty(note)
                            ? $"pace={after.pace:F2}"
                            : $"{note}, pace={after.pace:F2}";
                    }

                    tableLines.Add(FormatRow(asset.name, category, r, before, after, changePct, note));

                    // 근접 기대값 확인 (개별 5종 + 대검)
                    VerifyExpectedMeleeValues(asset.name, r, after, failures);
                }
            }

            if (failures.Count == failBefore)
            {
                passes.Add("근접 기대값 확인: 쌍검(23.5/73.3), 봉(21.4/78.5), 망치(27.6/89.7), 손도끼(27.2/96.0), 창(25.7/80.4), 채찍(25.1/77.9), 카타나(26.4/82.4), 건틀릿(25.1/78.1) 및 대검(0.62/s·31.2, 0.74/s·91.5~91.6) 일치");
            }
        }

        private static void VerifyExpectedMeleeValues(string weaponName, Rarity rarity, TempoMetrics after, List<string> failures)
        {
            if (TryGetCustomMeleeExpectation(weaponName, out CustomMeleeExpectation custom))
            {
                if (rarity == Rarity.Common)
                {
                    CheckApprox(weaponName + " Common hits/s", after.hitsPerSec, custom.targetHitsPerSec[0], TargetHitsTolerance, failures);
                    CheckApprox(weaponName + " Common DPS", after.dps, custom.commonDps, ExpectedDpsTolerance, failures);
                }
                else if (rarity == Rarity.Legendary)
                {
                    CheckApprox(weaponName + " Legendary hits/s", after.hitsPerSec, custom.targetHitsPerSec[4], TargetHitsTolerance, failures);
                    CheckApprox(weaponName + " Legendary DPS", after.dps, custom.legendaryDps, ExpectedDpsTolerance, failures);
                }
                return;
            }

            if (weaponName == "GreatSword" && rarity == Rarity.Common)
            {
                CheckApprox(weaponName + " Common hits/s", after.hitsPerSec, 0.62f, 0.02f, failures);
                CheckApprox(weaponName + " Common DPS", after.dps, 31.2f, 0.25f, failures);
            }
            else if (weaponName == "GreatSword" && rarity == Rarity.Legendary)
            {
                CheckApprox(weaponName + " Legendary hits/s", after.hitsPerSec, 0.74f, 0.02f, failures);
                CheckApprox(weaponName + " Legendary DPS", after.dps, 91.55f, 0.25f, failures);
            }
        }

        private static void CheckApprox(string label, float actual, float expected, float tolerance, List<string> failures)
        {
            if (Mathf.Abs(actual - expected) > tolerance)
            {
                failures.Add($"[근접 기대값] {label} 불일치: actual={actual:F2}, expected={expected:F2} (±{tolerance:F2})");
            }
        }

        private static void AppendObliterationRows(
            WeaponData asset,
            ObliterationWeaponData obData,
            Rarity[] rarities,
            List<string> tableLines,
            List<string> minimalChangeNotes)
        {
            float beamDuration = obData.BeamDuration;
            float tickSpan = Mathf.Max(0f, obData.DamageEndTime - obData.DamageStartTime);
            int ticks = Mathf.FloorToInt(tickSpan / Mathf.Max(0.01f, obData.tickInterval)) + 1;

            foreach (Rarity r in rarities)
            {
                float dmg = asset.damage * ExpectedDamageMultiplier(r);
                float oldCd = asset.cooldown * OldCooldownMultiplier(r);
                float newMult = asset.ResolveCooldownMultiplier(r);
                float newCd = asset.cooldown * newMult;
                float purePct = (OldCooldownMultiplier(r) / newMult - 1f) * 100f;

                TempoMetrics beforeNormal = new TempoMetrics
                {
                    hitsPerSec = ticks / (beamDuration + oldCd),
                    dps = dmg * ticks / (beamDuration + oldCd)
                };
                TempoMetrics afterNormal = new TempoMetrics
                {
                    hitsPerSec = ticks / (beamDuration + newCd),
                    dps = dmg * ticks / (beamDuration + newCd)
                };
                float normalPct = (afterNormal.hitsPerSec - beforeNormal.hitsPerSec) / beforeNormal.hitsPerSec * 100f;
                tableLines.Add(FormatRow(asset.name, "차징광선(일반)", r, beforeNormal, afterNormal, normalPct, "광선 유지시간 고정"));

                float chargeTime = Mathf.Max(0f, obData.maxChargeTime);
                TempoMetrics beforeFull = new TempoMetrics
                {
                    hitsPerSec = ticks / (chargeTime + beamDuration + oldCd),
                    dps = dmg * ticks / (chargeTime + beamDuration + oldCd)
                };
                TempoMetrics afterFull = new TempoMetrics
                {
                    hitsPerSec = ticks / (chargeTime + beamDuration + newCd),
                    dps = dmg * ticks / (chargeTime + beamDuration + newCd)
                };
                float fullPct = (afterFull.hitsPerSec - beforeFull.hitsPerSec) / beforeFull.hitsPerSec * 100f;
                tableLines.Add(FormatRow(asset.name, "차징광선(최대충전)", r, beforeFull, afterFull, fullPct, "속도 변화 적음(차징+광선 고정)"));

                if (r == Rarity.Legendary)
                {
                    minimalChangeNotes.Add($"{asset.name} (차징광선): 전설 일반 {normalPct:F1}%, 최대충전 {fullPct:F1}% (순수 쿨타임 기준 {purePct:F1}%)");
                }
            }
        }

        private static void AppendChargeableRows(
            WeaponData asset,
            ChargeableRangedWeapon prefab,
            Rarity[] rarities,
            List<string> tableLines,
            List<string> minimalChangeNotes)
        {
            float chargeTime = Mathf.Max(0f, asset.maxChargeTime);
            float fullChargeDamageMult = 1f;
            int fullChargeHitCount = 1;

            if (prefab is ChargedSpreadWeapon spread)
            {
                fullChargeHitCount = Mathf.Max(1, spread.maxProjectileCount);
            }
            else if (prefab is ChargedPiercingWeapon piercing)
            {
                fullChargeDamageMult = piercing.maxDamageMultiplier;
            }
            else if (prefab is ForestThornWeapon thorn)
            {
                fullChargeDamageMult = GetPrivateFloat(thorn, "maxDamageMultiplier", 2f);
            }

            foreach (Rarity r in rarities)
            {
                float dmg = asset.damage * ExpectedDamageMultiplier(r);
                float oldCd = asset.cooldown * OldCooldownMultiplier(r);
                float newMult = asset.ResolveCooldownMultiplier(r);
                float newCd = asset.cooldown * newMult;
                float purePct = (OldCooldownMultiplier(r) / newMult - 1f) * 100f;

                TempoMetrics beforeNormal = new TempoMetrics { hitsPerSec = 1f / oldCd, dps = dmg / oldCd };
                TempoMetrics afterNormal = new TempoMetrics { hitsPerSec = 1f / newCd, dps = dmg / newCd };
                float normalPct = (afterNormal.hitsPerSec - beforeNormal.hitsPerSec) / beforeNormal.hitsPerSec * 100f;
                tableLines.Add(FormatRow(asset.name, "차징원거리(일반)", r, beforeNormal, afterNormal, normalPct, string.Empty));

                float oldFullCycle = chargeTime + oldCd;
                float newFullCycle = chargeTime + newCd;
                TempoMetrics beforeFull = new TempoMetrics
                {
                    hitsPerSec = fullChargeHitCount / oldFullCycle,
                    dps = dmg * fullChargeDamageMult * fullChargeHitCount / oldFullCycle
                };
                TempoMetrics afterFull = new TempoMetrics
                {
                    hitsPerSec = fullChargeHitCount / newFullCycle,
                    dps = dmg * fullChargeDamageMult * fullChargeHitCount / newFullCycle
                };
                float fullPct = (afterFull.hitsPerSec - beforeFull.hitsPerSec) / beforeFull.hitsPerSec * 100f;
                tableLines.Add(FormatRow(asset.name, "차징원거리(최대충전)", r, beforeFull, afterFull, fullPct, "속도 변화 적음(차징시간 고정)"));

                if (r == Rarity.Legendary)
                {
                    minimalChangeNotes.Add($"{asset.name} (차징원거리 최대충전): 전설 타격/초 변화 {fullPct:F1}% (순수 쿨타임 기준 {purePct:F1}%)");
                }
            }
        }

        private static TempoMetrics EvaluateWeaponMetrics(
            WeaponData asset,
            WeaponBase prefab,
            float damage,
            float effectiveCooldown,
            out string category)
        {
            float safeCd = Mathf.Max(0.02f, effectiveCooldown);

            if (TryGetComboMelee(prefab, out ComboMeleeWeapon comboPrefab))
            {
                category = "근접콤보";
                float refCd = GetPrivateFloat(comboPrefab, "referenceCooldown", 0.3f);
                float maxPace = GetPrivateFloat(comboPrefab, "maxPace", 3f);
                float pace = Mathf.Clamp(refCd / safeCd, MeleePaceFloor, maxPace);

                ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(comboPrefab, "comboSteps");
                int totalPoses = 0;
                int totalHits = 0;
                float totalDamageRatio = 0f;
                if (steps != null)
                {
                    foreach (ComboMeleeWeapon.Step step in steps)
                    {
                        if (step == null || step.poses == null) continue;
                        totalPoses += step.poses.Length;
                        if (step.hits != null)
                        {
                            totalHits += step.hits.Length;
                            foreach (ComboMeleeWeapon.HitCue hit in step.hits)
                            {
                                totalDamageRatio += hit.damageRatio;
                            }
                        }
                    }
                }

                float cycle = totalPoses > 0 ? (totalPoses / 30f) / pace : safeCd;
                return new TempoMetrics
                {
                    hitsPerSec = totalHits > 0 ? totalHits / cycle : 1f / cycle,
                    dps = totalDamageRatio > 0f ? damage * totalDamageRatio / cycle : damage / cycle,
                    pace = pace,
                    hasPace = true
                };
            }

            if (TryGetWaningMoon(prefab, out WaningMoonWeapon moonPrefab))
            {
                category = "근접투척(그믐)";
                float refCd = GetPrivateFloat(moonPrefab, "referenceCooldown", 1.1f);
                float maxPace = GetPrivateFloat(moonPrefab, "maxPace", 3f);
                float pace = Mathf.Clamp(refCd / safeCd, MeleePaceFloor, maxPace);
                float windup = GetPrivateFloat(moonPrefab, "windupTime", 0.13f);
                float hold = GetPrivateFloat(moonPrefab, "holdTime", 0.06f);
                float swing = GetPrivateFloat(moonPrefab, "swingTime", 0.07f);
                float catchTime = GetPrivateFloat(moonPrefab, "catchTime", 0.1f);
                float outbound = 0.75f;
                if (asset.projectilePrefab != null && asset.projectilePrefab.TryGetComponent(out ReturningProj returning))
                {
                    outbound = GetPrivateFloat(returning, "outboundTime", 0.75f);
                }

                float animAndFlight = (windup + hold + swing + outbound * 2f + catchTime) / pace;
                float cycle = Mathf.Max(safeCd, animAndFlight);
                return new TempoMetrics
                {
                    hitsPerSec = 2f / cycle,
                    dps = damage * 2f / cycle,
                    pace = pace,
                    hasPace = true
                };
            }

            if (asset is OutlawWeaponData outlawData)
            {
                category = "장전원거리(무법자)";
                int mag = Mathf.Max(1, outlawData.magazineSize);
                float cycle = (mag - 1) * safeCd + Mathf.Max(0f, outlawData.emptyReloadDelay) + Mathf.Max(0.05f, outlawData.reloadDuration);
                return new TempoMetrics
                {
                    hitsPerSec = mag / cycle,
                    dps = damage * mag / cycle
                };
            }

            if (asset is CrimsonLotusWeaponData lotusData)
            {
                category = "유지레이저(홍련)";
                int ticks = Mathf.Max(1, lotusData.damageTickCount);
                float actualFireDuration = Mathf.Min(
                    Mathf.Max(0.01f, lotusData.fireDuration),
                    Mathf.Max(0, ticks - 1) * Mathf.Max(0.01f, lotusData.tickInterval));
                float cycle = actualFireDuration + safeCd;
                return new TempoMetrics
                {
                    hitsPerSec = ticks / cycle,
                    dps = damage * ticks / cycle
                };
            }

            if (prefab is FrenzyWeapon)
            {
                category = "연사원거리(광란)";
                return new TempoMetrics { hitsPerSec = 1f / safeCd, dps = damage / safeCd };
            }

            if (prefab is FrostStreamWeapon)
            {
                category = "지속방사(서리줄기)";
                return new TempoMetrics { hitsPerSec = 1f / safeCd, dps = damage / safeCd };
            }

            if (prefab is BlazeshadeWeapon)
            {
                category = "자동오라(불꽃장막)";
                return new TempoMetrics { hitsPerSec = 1f / safeCd, dps = damage / safeCd };
            }

            if (prefab is ValkyrieWeapon)
            {
                category = "드론연사(발키리)";
                return new TempoMetrics { hitsPerSec = 1f / safeCd, dps = damage / safeCd };
            }

            category = "일반원거리";
            return new TempoMetrics { hitsPerSec = 1f / safeCd, dps = damage / safeCd };
        }

        private static bool TryGetComboMelee(WeaponBase prefab, out ComboMeleeWeapon combo)
        {
            if (prefab is ComboMeleeWeapon direct)
            {
                combo = direct;
                return true;
            }

            if (prefab != null && prefab.TryGetComponent(out ComboMeleeWeapon attached))
            {
                combo = attached;
                return true;
            }

            combo = null;
            return false;
        }

        private static bool TryGetWaningMoon(WeaponBase prefab, out WaningMoonWeapon moon)
        {
            if (prefab is WaningMoonWeapon direct)
            {
                moon = direct;
                return true;
            }

            if (prefab != null && prefab.TryGetComponent(out WaningMoonWeapon attached))
            {
                moon = attached;
                return true;
            }

            moon = null;
            return false;
        }

        private static void VerifyMeleePaceFloor(List<WeaponData> activeWeapons, List<string> failures, List<string> passes)
        {
            int failBefore = failures.Count;
            List<string> verifiedNames = new List<string>();

            foreach (WeaponData asset in activeWeapons)
            {
                if (!TryGetComboMelee(asset.weaponPrefab, out ComboMeleeWeapon combo))
                {
                    continue;
                }

                float refCd = GetPrivateFloat(combo, "referenceCooldown", 0.3f);
                float maxPace = GetPrivateFloat(combo, "maxPace", 3f);
                verifiedNames.Add(asset.name);

                foreach (Rarity r in AllRarities)
                {
                    float cd = Mathf.Max(0.02f, asset.cooldown * asset.ResolveCooldownMultiplier(r));
                    float rawPace = refCd / cd;
                    float clampedPace = Mathf.Clamp(rawPace, MeleePaceFloor, maxPace);
                    if (rawPace <= MeleePaceFloor + 0.0001f)
                    {
                        failures.Add($"[근접 콤보 pace] {asset.name}({r}): rawPace={rawPace:F3}가 하한 {MeleePaceFloor}에 도달했습니다 (clamped={clampedPace:F3})");
                    }
                }
            }

            if (verifiedNames.Count != ExpectedMeleeComboCount)
            {
                failures.Add($"[근접 콤보 pace] ComboMeleeWeapon 활성 무기 수 불일치: actual={verifiedNames.Count} ({string.Join(", ", verifiedNames)}), expected={ExpectedMeleeComboCount}");
            }

            if (failures.Count == failBefore)
            {
                passes.Add($"근접 콤보 {ExpectedMeleeComboCount}종 전 등급 pace 하한 검증: {verifiedNames.Count}종({string.Join(", ", verifiedNames)}) 모두 5등급에서 하한({MeleePaceFloor}) 미도달 확인");
            }
        }

        private static void VerifyWaningMoonPaceFloor(List<WeaponData> activeWeapons, List<string> failures, List<string> passes)
        {
            int failBefore = failures.Count;
            List<string> verifiedNames = new List<string>();

            foreach (WeaponData asset in activeWeapons)
            {
                if (!TryGetWaningMoon(asset.weaponPrefab, out WaningMoonWeapon moon))
                {
                    continue;
                }

                float refCd = GetPrivateFloat(moon, "referenceCooldown", 1.1f);
                float maxPace = GetPrivateFloat(moon, "maxPace", 3f);
                verifiedNames.Add(asset.name);

                foreach (Rarity r in AllRarities)
                {
                    float cd = Mathf.Max(0.02f, asset.cooldown * asset.ResolveCooldownMultiplier(r));
                    float rawPace = refCd / cd;
                    float clampedPace = Mathf.Clamp(rawPace, MeleePaceFloor, maxPace);
                    if (rawPace <= MeleePaceFloor + 0.0001f)
                    {
                        failures.Add($"[그믐 pace] {asset.name}({r}): rawPace={rawPace:F3}가 하한 {MeleePaceFloor}에 도달했습니다 (clamped={clampedPace:F3})");
                    }
                }
            }

            if (verifiedNames.Count == 0)
            {
                failures.Add("[그믐 pace] WaningMoonWeapon 활성 무기를 찾지 못했습니다.");
            }

            if (failures.Count == failBefore)
            {
                passes.Add($"그믐(WaningMoonWeapon) 전 등급 pace 하한 별도 검증: {string.Join(", ", verifiedNames)} 5등급 모두 하한({MeleePaceFloor}) 미도달 확인");
            }
        }

        private static string FormatRow(
            string weaponName,
            string category,
            Rarity rarity,
            TempoMetrics before,
            TempoMetrics after,
            float changePct,
            string note)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} | {1} | {2} | {3:F2} -> {4:F2} ({5:+0.0;-0.0;0.0}%) | {6:F1} -> {7:F1} | {8}",
                weaponName,
                category,
                rarity,
                before.hitsPerSec,
                after.hitsPerSec,
                changePct,
                before.dps,
                after.dps,
                note);
        }

        private static float GetPrivateFloat(object target, string fieldName, float fallback)
        {
            if (target == null) return fallback;
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return field != null && field.FieldType == typeof(float) ? (float)field.GetValue(target) : fallback;
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            if (target == null) return null;
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return field != null ? field.GetValue(target) as T : null;
        }
    }
}
