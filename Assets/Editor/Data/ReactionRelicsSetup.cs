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
using Nytherion.Data.ScriptableObjects;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ReactionRelicsSetup
    {
        public const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/ReactionRelics";
        public const string SpriteFolder = "Assets/Nytherion/Art/Relics/Sprites/ReactionRelics";
        public const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        public const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        public const string ThermalShockTranscendencePath =
            "Assets/Nytherion/Data/ScriptableObjects/Relics/ThermalShockTranscendence.asset";
        public const string CorrosiveFlameTranscendencePath =
            "Assets/Nytherion/Data/ScriptableObjects/Relics/CorrosiveFlameTranscendence.asset";

        private const BindingFlags NonPublicInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private sealed class RelicSpec
        {
            public readonly string Id;
            public readonly string KoreanName;
            public readonly string EnglishName;
            public readonly Rarity Rarity;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly Func<RelicEffectModule> CreateModule;

            public RelicSpec(
                string id,
                string koreanName,
                string englishName,
                Rarity rarity,
                string descriptionKr,
                string descriptionEn,
                Func<RelicEffectModule> createModule)
            {
                Id = id;
                KoreanName = koreanName;
                EnglishName = englishName;
                Rarity = rarity;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                CreateModule = createModule;
            }
        }

        private static List<RelicSpec> BuildSpecs(ThermalShockExplosionVFX thermalExplosionPrefab)
        {
            return new List<RelicSpec>
            {
                new RelicSpec(
                    "Thermometer",
                    "온도계",
                    "Thermometer",
                    Rarity.Epic,
                    "[화상·냉기 동시 적중 시]\n• 화상과 냉기를 소모해 폭발\n• 주변 적 최대 4명에게 적중 피해의 80% 피해 (레벨당 +10%)\n• 같은 적에게는 1.5초마다 발동",
                    "[Hit with both Burn and Ice]\n• Consumes both to trigger an explosion\n• Deals 80% of hit damage to up to 4 nearby enemies (+10% / Lv)\n• Once every 1.5s per enemy",
                    () => new RelicEffectModule
                    {
                        description_KR = string.Empty,
                        description_EN = string.Empty,
                        condition = null,
                        effects = new List<RelicEffectBase>
                        {
                            new ThermalShockEffect
                            {
                                damageRatio = 0.8f,
                                damageRatioPerLevel = 0.1f,
                                explosionRadius = 1f,
                                maxTargets = 4,
                                explosionEffectPrefab = thermalExplosionPrefab,
                                consumeStatuses = true,
                                perTargetCooldown = 1.5f
                            }
                        }
                    }),
                new RelicSpec(
                    "RustyLantern",
                    "녹슨 등잔",
                    "Rusty Lantern",
                    Rarity.Epic,
                    "[화상·중독 동시 상태]\n• 화상·중독 지속 피해 +25% (레벨당 +5%)\n• 피해 간격 -25%",
                    "[Burning and Poisoned]\n• Burn and Poison damage +25% (+5% / Lv)\n• Damage interval -25%",
                    () => new RelicEffectModule
                    {
                        description_KR = string.Empty,
                        description_EN = string.Empty,
                        condition = null,
                        effects = new List<RelicEffectBase>
                        {
                            new CorrosiveFlameEffect
                            {
                                tickDamageMultiplier = 1.25f,
                                tickDamageMultiplierPerLevel = 0.05f,
                                tickIntervalMultiplier = 0.75f
                            }
                        }
                    })
            };
        }

        [MenuItem("Tools/Nytherion/유물/반응 유물 2종 생성")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            EnsureFolder(RelicFolder);

            ThermalShockExplosionVFX thermalExplosionPrefab = LoadThermalExplosionPrefab();
            if (thermalExplosionPrefab == null)
            {
                throw new InvalidOperationException("ThermalShockTranscendence.asset의 explosionEffectPrefab을 찾지 못했습니다.");
            }

            List<RelicSpec> specs = BuildSpecs(thermalExplosionPrefab);

            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (!File.Exists(spritePath))
                {
                    throw new InvalidOperationException("아이콘 PNG 누락: " + spritePath);
                }
            }

            bool reimportedAny = false;
            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (ConfigureIconImporter(spritePath))
                {
                    reimportedAny = true;
                }
            }
            if (reimportedAny)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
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
            List<string> createdOrUpdated = new List<string>();

            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (icon == null)
                {
                    throw new InvalidOperationException("스프라이트 로드 실패: " + spritePath);
                }

                string assetPath = RelicFolder + "/" + spec.Id + ".asset";
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
                if (relic == null)
                {
                    relic = ScriptableObject.CreateInstance<RelicData>();
                    AssetDatabase.CreateAsset(relic, assetPath);
                }

                relic.relicName = spec.Id;
                relic.koreanName = spec.KoreanName;
                relic.englishName = spec.EnglishName;
                relic.description_KR = spec.DescriptionKr;
                relic.description_EN = spec.DescriptionEn;
                relic.Image = icon;
                relic.rarity = spec.Rarity;
                relic.level = 1;
                relic.isDisabled = false;
                relic.saveOnly = false;
                relic.preserveCustomInfluenceZones = false;
                relic.synergySeriesId = string.Empty;
                relic.synergySetBonusData = null;
                relic.unlockMilestoneID = string.Empty;
                relic.shape = new List<Vector2Int> { Vector2Int.zero };
                relic.effectModules = new List<RelicEffectModule> { spec.CreateModule() };

                RelicInfluencePolicy.Normalize(relic);
                EditorUtility.SetDirty(relic);

                int existingIndex = database.allRelics.IndexOf(relic);
                if (existingIndex < 0)
                {
                    database.allRelics.Add(relic);
                    EditorUtility.SetDirty(database);
                }
                else
                {
                    for (int i = database.allRelics.Count - 1; i > existingIndex; i--)
                    {
                        if (database.allRelics[i] == relic)
                        {
                            database.allRelics.RemoveAt(i);
                            EditorUtility.SetDirty(database);
                        }
                    }
                }

                RegisterLocalizationEntry(localizationCollection, relic);
                createdOrUpdated.Add(spec.Id);
            }

            if (localizationCollection != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            Debug.Log("[ReactionRelicsSetup] 반응 유물 2종 설정 완료");
        }

        private static ThermalShockExplosionVFX LoadThermalExplosionPrefab()
        {
            RelicTranscendenceData data = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(ThermalShockTranscendencePath);
            ThermalShockEffect effect = data?.effectModules?
                .Where(m => m != null && m.effects != null)
                .SelectMany(m => m.effects)
                .OfType<ThermalShockEffect>()
                .FirstOrDefault();
            return effect?.explosionEffectPrefab;
        }

        private static bool ConfigureIconImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }
            if (importer == null)
            {
                throw new InvalidOperationException("TextureImporter를 찾지 못했습니다: " + assetPath);
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, 32f)) { importer.spritePixelsPerUnit = 32f; changed = true; }
            if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }

            if (changed)
            {
                importer.SaveAndReimport();
            }

            return changed;
        }

        private static void RegisterLocalizationEntry(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || relic == null) return;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                SetOrUpdateEntry(table, LocalizationKeys.RelicName(relic.relicName), isKo ? relic.koreanName : relic.englishName);
                SetOrUpdateEntry(table, LocalizationKeys.RelicDescription(relic.relicName), isKo ? relic.description_KR : relic.description_EN);
                EditorUtility.SetDirty(table);
            }
        }

        private static void SetOrUpdateEntry(StringTable table, string key, string value)
        {
            StringTableEntry existing = table.GetEntry(key);
            if (existing != null)
            {
                existing.Value = value;
            }
            else
            {
                table.AddEntry(key, value);
            }
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace("\\", "/");
            string name = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, name);
        }

    }
}
