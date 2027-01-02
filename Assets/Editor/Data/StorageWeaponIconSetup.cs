using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using Nytherion.UI.Inventory.Utils;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 보관함·분해·툴팁·끌기 전용 무기 아이콘(두꺼운 외곽선) 임포트·연결 및 산군 수정 스프라이트 검증 도구.
    /// </summary>
    public static class StorageWeaponIconSetup
    {

        private const string StorageIconsRoot = "Assets/Nytherion/Art/Combat/Weapons/Icons/Storage";
        private const string WeaponsRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";

        [MenuItem("Tools/Nytherion/Inventory/보관함 무기 아이콘 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Dictionary<string, Sprite> storageSprites = ConfigureAndLoadStorageIcons();
            int updatedWeapons = AssignStorageIconsToAllWeapons(storageSprites);
            AssetDatabase.SaveAssets();
            Debug.Log($"[StorageWeaponIconSetup] 보관함 무기 아이콘 적용 완료 ({updatedWeapons}종 갱신)");
        }

        private static Dictionary<string, Sprite> ConfigureAndLoadStorageIcons()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { StorageIconsRoot });
            var toReimport = new List<string>();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith("_StorageIcon.png", StringComparison.OrdinalIgnoreCase)) continue;

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);

                    bool dirty = importer.textureType != TextureImporterType.Sprite ||
                                 importer.spriteImportMode != SpriteImportMode.Single ||
                                 !Mathf.Approximately(importer.spritePixelsPerUnit, 32f) ||
                                 importer.filterMode != FilterMode.Point ||
                                 importer.textureCompression != TextureImporterCompression.Uncompressed ||
                                 importer.mipmapEnabled ||
                                 !importer.alphaIsTransparency ||
                                 importer.wrapMode != TextureWrapMode.Clamp ||
                                 settings.spriteMeshType != SpriteMeshType.FullRect;

                    if (dirty)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.spritePixelsPerUnit = 32f;
                        importer.filterMode = FilterMode.Point;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.mipmapEnabled = false;
                        importer.alphaIsTransparency = true;
                        importer.wrapMode = TextureWrapMode.Clamp;
                        importer.ReadTextureSettings(settings);
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        importer.SetTextureSettings(settings);
                        toReimport.Add(path);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            foreach (string path in toReimport)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            return LoadStorageIconsOnly();
        }

        private static Dictionary<string, Sprite> LoadStorageIconsOnly()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { StorageIconsRoot });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) dict[sp.name] = sp;
            }
            return dict;
        }

        private static Sprite ResolveStorageSprite(Sprite originalIcon, WeaponData weapon, Dictionary<string, Sprite> storageSprites)
        {
            if (weapon != null && string.Equals(weapon.name, "ValkyrieEmergencyPistol", StringComparison.OrdinalIgnoreCase))
            {
                if (storageSprites.TryGetValue("Valkyrie_EmergencyPistol_StorageIcon", out Sprite pistolSp))
                    return pistolSp;
            }

            if (originalIcon == null) return null;
            string name = originalIcon.name;

            if (name.EndsWith("_Icon", StringComparison.OrdinalIgnoreCase))
            {
                string candidate = name.Substring(0, name.Length - "_Icon".Length) + "_StorageIcon";
                if (storageSprites.TryGetValue(candidate, out Sprite sp)) return sp;
            }

            if (storageSprites.TryGetValue(name + "_StorageIcon", out Sprite directSp))
                return directSp;

            return null;
        }

        private static int AssignStorageIconsToAllWeapons(Dictionary<string, Sprite> storageSprites)
        {
            WeaponData[] weapons = LoadAllWeapons();
            int updated = 0;

            foreach (WeaponData weapon in weapons)
            {
                if (weapon.isDisabled) continue;

                bool changed = false;

                Sprite baseStorage = ResolveStorageSprite(weapon.icon, weapon, storageSprites);
                if (baseStorage != null && weapon.storageIcon != baseStorage)
                {
                    weapon.storageIcon = baseStorage;
                    changed = true;
                }

                if (weapon.tierVisuals != null && weapon.tierVisuals.Length > 0)
                {
                    for (int i = 0; i < weapon.tierVisuals.Length; i++)
                    {
                        Sprite srcIcon = weapon.tierVisuals[i].icon != null ? weapon.tierVisuals[i].icon : weapon.icon;
                        Sprite tierStorage = ResolveStorageSprite(srcIcon, weapon, storageSprites);
                        if (tierStorage != null && weapon.tierVisuals[i].storageIcon != tierStorage)
                        {
                            WeaponTierVisual v = weapon.tierVisuals[i];
                            v.storageIcon = tierStorage;
                            weapon.tierVisuals[i] = v;
                            changed = true;
                        }
                    }
                }

                if (weapon.rarityIcons != null && weapon.rarityIcons.Length > 0)
                {
                    Sprite[] nextRarityStorage = new Sprite[weapon.rarityIcons.Length];
                    bool anyMatched = false;
                    for (int i = 0; i < weapon.rarityIcons.Length; i++)
                    {
                        Sprite matched = ResolveStorageSprite(weapon.rarityIcons[i], weapon, storageSprites);
                        if (matched != null) anyMatched = true;
                        // 등급별 보관함 그림이 아직 없는 칸은 일반 그림으로 폴백하지 않도록 해당 등급 원래 아이콘을 채운다.
                        nextRarityStorage[i] = matched != null ? matched : weapon.rarityIcons[i];
                    }

                    if (anyMatched)
                    {
                        bool differs = weapon.rarityStorageIcons == null ||
                                       weapon.rarityStorageIcons.Length != nextRarityStorage.Length;
                        if (!differs)
                        {
                            for (int i = 0; i < nextRarityStorage.Length; i++)
                            {
                                if (weapon.rarityStorageIcons[i] != nextRarityStorage[i])
                                {
                                    differs = true;
                                    break;
                                }
                            }
                        }

                        if (differs)
                        {
                            weapon.rarityStorageIcons = nextRarityStorage;
                            changed = true;
                        }
                    }
                }

                if (weapon is ShotgunWeaponData shotgun && shotgun.tierConfigs != null && shotgun.tierConfigs.Length > 0)
                {
                    for (int i = 0; i < shotgun.tierConfigs.Length; i++)
                    {
                        Sprite srcIcon = shotgun.tierConfigs[i].icon != null ? shotgun.tierConfigs[i].icon : weapon.icon;
                        Sprite tierStorage = ResolveStorageSprite(srcIcon, weapon, storageSprites);
                        if (tierStorage != null && shotgun.tierConfigs[i].storageIcon != tierStorage)
                        {
                            ShotgunTierConfig cfg = shotgun.tierConfigs[i];
                            cfg.storageIcon = tierStorage;
                            shotgun.tierConfigs[i] = cfg;
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    EditorUtility.SetDirty(weapon);
                    updated++;
                }
            }

            return updated;
        }

        private static WeaponData[] LoadAllWeapons()
        {
            return AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null)
                .OrderBy(w => w.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

    }
}
