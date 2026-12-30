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
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    /// <summary>
    /// 근접 5종(TwinDagger, BattleStaff, Hammer, Hatchet, Spear)의 등급별 목표 초당 타격에 맞춰
    /// WeaponData.rarityCooldownMultipliers를 계산·적용하고 해당 5개 에셋만 저장합니다.
    /// </summary>
    [InitializeOnLoad]
    public static class MeleeTempoSetup
    {
        private const string VersionHeader = "attack-tempo-v2";
        private const string OutputDir = "output/attack-tempo";
        private const string RequestPath = OutputDir + "/setup.request";
        private const string OutputPath = OutputDir + "/setup.txt";
        private const string WeaponsRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const float MeleePaceFloor = 0.5f;

        private struct MeleeTargetSpec
        {
            public string assetName;
            public float[] targetHitsPerSec;
        }

        private static readonly MeleeTargetSpec[] TargetSpecs =
        {
            new MeleeTargetSpec { assetName = "TwinDagger",  targetHitsPerSec = new[] { 4.00f, 4.25f,  4.50f, 4.75f,  5.00f } },
            new MeleeTargetSpec { assetName = "BattleStaff", targetHitsPerSec = new[] { 1.50f, 1.675f, 1.85f, 2.025f, 2.20f } },
            new MeleeTargetSpec { assetName = "Hammer",      targetHitsPerSec = new[] { 1.00f, 1.075f, 1.15f, 1.225f, 1.30f } },
            new MeleeTargetSpec { assetName = "Hatchet",     targetHitsPerSec = new[] { 1.70f, 1.875f, 2.05f, 2.225f, 2.40f } },
            new MeleeTargetSpec { assetName = "Spear",       targetHitsPerSec = new[] { 1.60f, 1.70f,  1.80f, 1.90f,  2.00f } },
            new MeleeTargetSpec { assetName = "Whip",        targetHitsPerSec = new[] { 3.49f, 3.70f,  3.91f, 4.12f,  4.33f } },
            new MeleeTargetSpec { assetName = "Katana",      targetHitsPerSec = new[] { 1.83f, 1.94f,  2.05f, 2.17f,  2.29f } },
            new MeleeTargetSpec { assetName = "Gauntlet",    targetHitsPerSec = new[] { 5.29f, 5.61f,  5.93f, 6.25f,  6.57f } }
        };

        static MeleeTempoSetup()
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
                ApplyMeleeTempoMultipliers();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(OutputPath, VersionHeader + "\nFAIL: " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Setup/Melee Tempo Setup")]
        public static void RunSetupMenu()
        {
            ApplyMeleeTempoMultipliers();
        }

        public static void ApplyMeleeTempoMultipliers()
        {
            Directory.CreateDirectory(OutputDir);

            List<string> lines = new List<string>();
            int updatedCount = 0;

            foreach (MeleeTargetSpec spec in TargetSpecs)
            {
                WeaponData asset = FindWeaponAsset(spec.assetName);
                if (asset == null)
                {
                    throw new InvalidOperationException($"무기 에셋을 찾지 못했습니다: {spec.assetName}");
                }

                if (!TryGetComboMelee(asset.weaponPrefab, out ComboMeleeWeapon combo))
                {
                    throw new InvalidOperationException($"{spec.assetName} 프리팹에 ComboMeleeWeapon 컴포넌트가 없습니다.");
                }

                float baseHitsPerSec = ComputeHitsPerSecAtCooldownMultiplierOne(asset, combo);
                float[] computed = new float[5];
                for (int i = 0; i < 5; i++)
                {
                    float raw = baseHitsPerSec / spec.targetHitsPerSec[i];
                    computed[i] = Mathf.Round(raw * 10000f) / 10000f;
                }

                bool changed = !AreArraysEqual(asset.rarityCooldownMultipliers, computed);
                if (changed)
                {
                    asset.rarityCooldownMultipliers = computed;
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    updatedCount++;
                }

                lines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} | baseHits/s={1:F4} | mult=[{2:F4}, {3:F4}, {4:F4}, {5:F4}, {6:F4}] | {7}",
                    spec.assetName,
                    baseHitsPerSec,
                    computed[0], computed[1], computed[2], computed[3], computed[4],
                    changed ? "SAVED" : "UNCHANGED"));
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(VersionHeader);
            sb.AppendLine("STATUS: PASS");
            sb.AppendLine($"UPDATED_ASSETS: {updatedCount}/{TargetSpecs.Length}");
            sb.AppendLine();
            sb.AppendLine($"=== 근접 {TargetSpecs.Length}종 등급별 공격 간격 배율 (Common / Uncommon / Rare / Epic / Legendary) ===");
            foreach (string line in lines)
            {
                sb.AppendLine(line);
            }

            File.WriteAllText(OutputPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[MeleeTempoSetup] 완료 (갱신 {updatedCount}개) -> {OutputPath}");
        }

        private static WeaponData FindWeaponAsset(string assetName)
        {
            string directPath = $"{WeaponsRoot}/{assetName}.asset";
            WeaponData direct = AssetDatabase.LoadAssetAtPath<WeaponData>(directPath);
            if (direct != null) return direct;

            string[] guids = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                WeaponData candidate = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
                if (candidate != null && candidate.name == assetName)
                {
                    return candidate;
                }
            }

            return null;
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

        private static float ComputeHitsPerSecAtCooldownMultiplierOne(WeaponData asset, ComboMeleeWeapon combo)
        {
            float refCd = GetPrivateFloat(combo, "referenceCooldown", 0.3f);
            float maxPace = GetPrivateFloat(combo, "maxPace", 3f);
            float safeCd = Mathf.Max(0.02f, asset.cooldown);
            float pace = Mathf.Clamp(refCd / safeCd, MeleePaceFloor, maxPace);

            ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
            int totalPoses = 0;
            int totalHits = 0;
            if (steps != null)
            {
                foreach (ComboMeleeWeapon.Step step in steps)
                {
                    if (step == null || step.poses == null) continue;
                    totalPoses += step.poses.Length;
                    if (step.hits != null)
                    {
                        totalHits += step.hits.Length;
                    }
                }
            }

            if (totalPoses <= 0 || totalHits <= 0)
            {
                throw new InvalidOperationException($"{asset.name}의 comboSteps 포즈/타격 수가 올바르지 않습니다 (poses={totalPoses}, hits={totalHits}).");
            }

            float cycle = (totalPoses / 30f) / pace;
            return totalHits / cycle;
        }

        private static bool AreArraysEqual(float[] current, float[] target)
        {
            if (current == null || target == null || current.Length != target.Length)
            {
                return false;
            }

            for (int i = 0; i < current.Length; i++)
            {
                if (Mathf.Abs(current[i] - target[i]) > 0.00001f)
                {
                    return false;
                }
            }

            return true;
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
