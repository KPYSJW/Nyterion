using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.UI.Inventory;
using Nytherion.UI.Skill;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class SkillIconsBatch10Setup
    {
        private const string OutputDir = "output/skill-icons";
        private const string ManifestPath = OutputDir + "/manifest.json";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string QuickSlotPrefabPath = "Assets/Prefabs/UI/QuickSlot/QuickSlotUI 1.prefab";
        private const string QuickSlotIconsDir = "Assets/Nytherion/Art/Skills/Icons/QuickSlot";
        private const string SkillBookTexturePath = "Assets/Nytherion/Art/UI/Skills/Book/Skill_Book.png";
        private const string TooltipPrefabPath = "Assets/Prefabs/UI/Skills/SkillTooltip.prefab";
        private const string StorageSlotPrefabPath = "Assets/Prefabs/UI/Skills/SkillStorageSlot.prefab";
        private const string EquipSlotPrefabPath = "Assets/Prefabs/UI/Skills/SkillEquipSlot.prefab";

        [Serializable]
        private sealed class Entry
        {
            public string name;
            public string assetPath;
            public string storagePath;
            public string equipPath;
            public string storageSrc;
            public string equipSrc;
            public string expectedGuid;
        }

        [Serializable]
        private sealed class EntryListWrapper
        {
            public Entry[] items;
        }

        private static Entry[] LoadManifest()
        {
            string raw = File.ReadAllText(ManifestPath, Encoding.UTF8).Trim();
            string wrapped = "{\"items\":" + raw + "}";
            EntryListWrapper w = JsonUtility.FromJson<EntryListWrapper>(wrapped);
            return w?.items ?? Array.Empty<Entry>();
        }

        private static Sprite ConfigureSingleIcon(string assetPath, int expectedSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new MissingReferenceException("TextureImporter가 없습니다: " + assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePivot = new Vector2(0.5f, 0.5f);

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp == null) throw new MissingReferenceException("Sprite 로드 실패: " + assetPath);
            if (Mathf.RoundToInt(sp.rect.width) != expectedSize || Mathf.RoundToInt(sp.rect.height) != expectedSize)
                throw new InvalidOperationException($"스프라이트 영역 불일치({assetPath}): {sp.rect}, 기대 {expectedSize}x{expectedSize}");
            return sp;
        }

        [MenuItem("Tools/Nytherion/Skills/8번 스킬 아이콘 31종 적용")]
        public static void ApplyIcons()
        {
            Directory.CreateDirectory(OutputDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Entry[] entries = LoadManifest();
            var lines = new List<string>();

            foreach (Entry e in entries)
            {
                string currentGuid = AssetDatabase.AssetPathToGUID(e.storagePath);
                if (currentGuid != e.expectedGuid)
                    throw new InvalidOperationException($"GUID 불일치({e.name}): {currentGuid} != {e.expectedGuid}");

                Sprite storageSprite = ConfigureSingleIcon(e.storagePath, 32);
                Sprite equipSprite = ConfigureSingleIcon(e.equipPath, 42);

                SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(e.assetPath);
                if (skill == null) throw new MissingReferenceException("SkillData가 없습니다: " + e.assetPath);
                skill.icon = storageSprite;
                skill.equipIcon = equipSprite;

                string equipFileName = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(skill.equipIcon));
                if (!equipFileName.EndsWith("_Equip", StringComparison.Ordinal))
                    throw new InvalidOperationException($"equipIcon 이름 형식 불일치({e.assetPath}): {equipFileName}");
                string baseName = equipFileName.Substring(0, equipFileName.Length - "_Equip".Length);
                string quickPath = $"{QuickSlotIconsDir}/{baseName}_Quick.png";
                Sprite quickSprite = ConfigureSingleIcon(quickPath, 32);
                skill.quickSlotIcon = quickSprite;

                EditorUtility.SetDirty(skill);
                lines.Add($"OK {e.name}: icon={e.storagePath}({currentGuid}), equip={e.equipPath}, quick={quickPath}");
            }

            AssetDatabase.ImportAsset(SkillBookTexturePath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SkillIconsBatch10Setup] 스킬 아이콘 {entries.Length}종 적용 완료");
        }

    }
}
