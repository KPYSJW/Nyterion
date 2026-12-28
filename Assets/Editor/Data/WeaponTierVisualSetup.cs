using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class WeaponTierVisualSetup
    {
        private const string RequestDir = "output/weapon-tier-visuals";
        private const string RequestFile = RequestDir + "/setup.request";
        private const string ResultFile = RequestDir + "/verification.txt";

        private const string WeaponDataFolder = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const string SpriteRootFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites";
        private const string IconRootFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons";
        private const float DefaultPixelsPerUnit = 32f;

        private static readonly string[] TargetWeapons =
        {
            "Afterglow",
            "Blazeshade",
            "Corrosion",
            "CrimsonLotus",
            "Ember",
            "EvilEye",
            "ForestThorn",
            "Frenzy",
            "FrostStream",
            "Icicle",
            "Ignition",
            "Isolation",
            "Obliteration",
            "Pyrofall",
            "Radiance",
            "ShamanStaff",
            "SpiritsGuidance",
            "Stormbringer"
        };

        private static readonly (Rarity rarity, string suffix)[] Tiers =
        {
            (Rarity.Common, "Common"),
            (Rarity.Uncommon, "Uncommon"),
            (Rarity.Rare, "Rare"),
            (Rarity.Epic, "Epic"),
            (Rarity.Legendary, "Legendary")
        };

        static WeaponTierVisualSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile))
            {
                return;
            }

            File.Delete(RequestFile);
            try
            {
                string report = ApplyAllTierVisualsInternal();
                Directory.CreateDirectory(RequestDir);
                File.WriteAllText(ResultFile, report, Encoding.UTF8);
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(RequestDir);
                File.WriteAllText(ResultFile, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Weapons/Apply Tier Visuals")]
        public static void ApplyAllTierVisuals()
        {
            string report = ApplyAllTierVisualsInternal();
            Debug.Log(report);
        }

        private static string ApplyAllTierVisualsInternal()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("등급별 무기 외형 적용은 편집 모드에서 실행해 주세요.");
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            StringBuilder report = new StringBuilder();
            report.AppendLine("PASS Weapon tier visuals applied.");
            int totalWeaponsUpdated = 0;
            int totalTierEntries = 0;

            foreach (string weaponName in TargetWeapons)
            {
                string dataPath = $"{WeaponDataFolder}/{weaponName}.asset";
                WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(dataPath);
                if (data == null)
                {
                    throw new InvalidOperationException($"WeaponData 에셋을 찾을 수 없습니다: {dataPath}");
                }

                ReadSpriteImportReference(data.weaponSprite, out float weaponPpu, out int weaponAlignment, out Vector2 weaponPivot);
                ReadSpriteImportReference(data.icon, out float iconPpu, out int iconAlignment, out Vector2 iconPivot);

                List<WeaponTierVisual> visuals = new List<WeaponTierVisual>();
                WeaponTierVisual? commonVisual = null;

                foreach (var tier in Tiers)
                {
                    string spritePath = $"{SpriteRootFolder}/{weaponName}/{weaponName}_{tier.suffix}.png";
                    string iconPath = $"{IconRootFolder}/{weaponName}/{weaponName}_{tier.suffix}_Icon.png";
                    bool hasSprite = File.Exists(spritePath);
                    bool hasIcon = File.Exists(iconPath);

                    if (!hasSprite && !hasIcon)
                    {
                        continue;
                    }

                    Sprite tierSprite = hasSprite
                        ? ConfigureSingleSprite(spritePath, weaponPpu, weaponAlignment, weaponPivot)
                        : null;
                    Sprite tierIcon = hasIcon
                        ? ConfigureSingleSprite(iconPath, iconPpu, iconAlignment, iconPivot)
                        : null;

                    if (hasSprite && tierSprite == null)
                    {
                        throw new InvalidOperationException($"스프라이트 임포트 실패: {spritePath}");
                    }
                    if (hasIcon && tierIcon == null)
                    {
                        throw new InvalidOperationException($"아이콘 임포트 실패: {iconPath}");
                    }

                    WeaponTierVisual entry = new WeaponTierVisual
                    {
                        rarity = tier.rarity,
                        weaponSprite = tierSprite,
                        icon = tierIcon
                    };
                    visuals.Add(entry);
                    if (tier.rarity == Rarity.Common)
                    {
                        commonVisual = entry;
                    }
                }

                if (visuals.Count == 0)
                {
                    throw new InvalidOperationException($"적용할 등급별 이미지가 없습니다: {weaponName}");
                }

                data.tierVisuals = visuals.ToArray();
                if (commonVisual.HasValue)
                {
                    if (commonVisual.Value.weaponSprite != null)
                    {
                        data.weaponSprite = commonVisual.Value.weaponSprite;
                    }
                    if (commonVisual.Value.icon != null)
                    {
                        data.icon = commonVisual.Value.icon;
                    }
                }

                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);

                totalWeaponsUpdated++;
                totalTierEntries += visuals.Count;
                report.AppendLine(
                    $"- {weaponName}: {visuals.Count} tiers (ppu={weaponPpu}, pivot=({weaponPivot.x:0.######}, {weaponPivot.y:0.######}), defaultCommon={commonVisual.HasValue})");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            report.AppendLine($"Total: {totalWeaponsUpdated} weapons updated, {totalTierEntries} tier entries wired.");
            return report.ToString();
        }

        private static void ReadSpriteImportReference(
            Sprite referenceSprite,
            out float pixelsPerUnit,
            out int alignment,
            out Vector2 pivot)
        {
            pixelsPerUnit = DefaultPixelsPerUnit;
            alignment = (int)SpriteAlignment.Center;
            pivot = new Vector2(0.5f, 0.5f);

            if (referenceSprite == null) return;

            string assetPath = AssetDatabase.GetAssetPath(referenceSprite);
            if (string.IsNullOrEmpty(assetPath)) return;

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (importer.spritePixelsPerUnit > 0f)
            {
                pixelsPerUnit = importer.spritePixelsPerUnit;
            }
            alignment = settings.spriteAlignment;
            pivot = settings.spritePivot;
        }

        private static Sprite ConfigureSingleSprite(string path, float pixelsPerUnit, int alignment, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = alignment;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
