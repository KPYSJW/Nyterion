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
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Nytherion.Editor
{
    public static class AfterimageRelicSetup
    {
        public const string RelicRoot = "Assets/Nytherion/Data/ScriptableObjects/Relics";
        public const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/Afterimage";
        public const string SetAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/AfterimageSet.asset";
        public const string SpriteFolder = "Assets/Nytherion/Art/Relics/Sprites/Afterimage";
        public const string SetIconPath = "Assets/Nytherion/Art/UI/Relics/AfterimageIcon.png";
        public const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        public const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        public const string SeriesId = "AfterimageSeries";

        private const string MeleeWeaponPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/GreatSword.asset";
        private const string SecondMeleeWeaponPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Spear.asset";
        private const string RangedWeaponPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Afterglow.asset";
        private const string SkillMeteoritePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics/Meteorite.asset";
        private const float FloatTolerance = 0.001f;

        private static readonly Color SetBadgeBackgroundColor = new Color(0.114f, 0.094f, 0.275f, 0.96f);
        private static readonly Color SetBadgeTextColor = new Color(0.98f, 0.97f, 1.0f, 1f);

        private static readonly string[] ExistingSetRelicPaths =
        {
            RelicRoot + "/SimpleStats/LeatherBracelet.asset",
            RelicRoot + "/SimpleStats/SharpClaw.asset",
            RelicRoot + "/SimpleStats/Meteorite.asset",
            RelicRoot + "/SimpleStats/LeadenWeight.asset",
            RelicRoot + "/SimpleStats/WyvernEmblem.asset",
            RelicRoot + "/CombatUtility/AncientBlade.asset",
            RelicRoot + "/CombatUtility/BrokenFan.asset",
            RelicRoot + "/CombatUtility/FlurryBracelet.asset",
            RelicRoot + "/CombatUtility/SpearSash.asset",
            RelicRoot + "/CombatUtility/TatamiRoll.asset",
            RelicRoot + "/BuildRelics/Stump.asset"
        };

        private sealed class NewRelicSpec
        {
            public readonly string Id;
            public readonly string KoreanName;
            public readonly string EnglishName;
            public readonly Rarity Rarity;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly Func<List<RelicEffectModule>> CreateModules;

            public string AssetPath => RelicFolder + "/" + Id + ".asset";
            public string SpritePath => SpriteFolder + "/" + Id + ".png";

            public NewRelicSpec(
                string id,
                string koreanName,
                string englishName,
                Rarity rarity,
                string descriptionKr,
                string descriptionEn,
                Func<List<RelicEffectModule>> createModules)
            {
                Id = id;
                KoreanName = koreanName;
                EnglishName = englishName;
                Rarity = rarity;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                CreateModules = createModules;
            }
        }

        private static readonly NewRelicSpec[] NewRelicSpecs =
        {
            new NewRelicSpec(
                "Metronome",
                "메트로놈",
                "Metronome",
                Rarity.Legendary,
                "[근접 무기 장착 시]\n• 근접 공격 4회마다 네 번째 공격의 피해 +100% (레벨당 +15%), 범위 +30%",
                "[Melee Weapon Equipped]\n• Every 4th melee attack deals +100% damage (+15% / Lv) with +30% range",
                () => new List<RelicEffectModule>
                {
                    new RelicEffectModule
                    {
                        condition = new MeleeWeaponCondition(),
                        effects = new List<RelicEffectBase>
                        {
                            new MetronomeRelicEffect
                            {
                                attackInterval = 4,
                                baseDamageBonus = 1.00f,
                                damageBonusPerLevel = 0.15f,
                                sizeBonus = 0.30f
                            }
                        },
                        description_KR = string.Empty,
                        description_EN = string.Empty
                    }
                }),
            new NewRelicSpec(
                "TapeMeasure",
                "줄자",
                "Tape Measure",
                Rarity.Epic,
                "[근접 무기 장착 시]\n• 효과 범위 +15% (레벨당 +2%)\n• 공격력 +10% (레벨당 +2%)",
                "[Melee Weapon Equipped]\n• Effect Size +15% (+2% / Lv)\n• Attack Damage +10% (+2% / Lv)",
                () => new List<RelicEffectModule>
                {
                    new RelicEffectModule
                    {
                        condition = new MeleeWeaponCondition(),
                        effects = new List<RelicEffectBase>
                        {
                            new StatRelicEffect
                            {
                                statModifiers = new List<StatModifier>
                                {
                                    new StatModifier
                                    {
                                        stat = StatType.ProjectileSize,
                                        value = 0.15f,
                                        valuePerLevel = 0.02f,
                                        isPercentage = true
                                    },
                                    new StatModifier
                                    {
                                        stat = StatType.RangedDamage,
                                        value = 0.10f,
                                        valuePerLevel = 0.02f,
                                        isPercentage = true
                                    }
                                }
                            }
                        },
                        description_KR = string.Empty,
                        description_EN = string.Empty
                    }
                }),
            new NewRelicSpec(
                "Film",
                "필름",
                "Film",
                Rarity.Epic,
                "[근접 무기 장착 시]\n• 근접 공격 3회마다 잔상이 같은 범위에 40% 피해 (레벨당 +5%p)",
                "[Melee Weapon Equipped]\n• Every 3rd melee attack spawns an afterimage dealing 40% damage in the same area (+5%p / Lv)",
                () => new List<RelicEffectModule>
                {
                    new RelicEffectModule
                    {
                        condition = new MeleeWeaponCondition(),
                        effects = new List<RelicEffectBase>
                        {
                            new AfterimageFilmRelicEffect
                            {
                                attackInterval = 3,
                                baseDamageRatio = 0.40f,
                                damageRatioPerLevel = 0.05f
                            }
                        },
                        description_KR = string.Empty,
                        description_EN = string.Empty
                    }
                })
        };

        [MenuItem("Tools/Nytherion/Afterimage/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            EnsureFolder(RelicFolder);

            // 1. 아이콘 존재 확인 및 임포트 설정
            var missingIcons = new List<string>();
            if (!File.Exists(SetIconPath)) missingIcons.Add(SetIconPath);
            foreach (NewRelicSpec spec in NewRelicSpecs)
            {
                if (!File.Exists(spec.SpritePath)) missingIcons.Add(spec.SpritePath);
            }
            if (missingIcons.Count > 0)
            {
                throw new InvalidOperationException("아이콘 PNG 누락: " + string.Join(", ", missingIcons));
            }

            bool reimportedAny = ConfigureSpriteImporter(SetIconPath);
            foreach (NewRelicSpec spec in NewRelicSpecs)
            {
                if (ConfigureSpriteImporter(spec.SpritePath)) reimportedAny = true;
            }
            if (reimportedAny)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            Sprite setIcon = AssetDatabase.LoadAssetAtPath<Sprite>(SetIconPath);
            if (setIcon == null)
            {
                throw new InvalidOperationException("세트 아이콘 스프라이트 로드 실패: " + SetIconPath);
            }

            // 2. AfterimageSet.asset 생성/갱신
            RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
            if (setData == null)
            {
                setData = ScriptableObject.CreateInstance<RelicSetBonusData>();
                AssetDatabase.CreateAsset(setData, SetAssetPath);
            }

            setData.setName_KR = "잔상";
            setData.setName_EN = "Afterimage";
            setData.statusIcon = setIcon;
            setData.badgeBackgroundColor = SetBadgeBackgroundColor;
            setData.badgeTextColor = SetBadgeTextColor;
            setData.description_KR = "근접 무기 장착 시 공격력과 공격 속도를 강화합니다.";
            setData.description_EN = "Boosts attack damage and attack speed while a melee weapon is equipped.";
            setData.synergySeriesId = SeriesId;
            if (setData.linkedTranscendenceEffects == null)
            {
                setData.linkedTranscendenceEffects = new List<RelicTranscendenceData>();
            }
            setData.bonusModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "[근접 무기 장착 시] 공격력 +8%",
                    description_EN = "[Melee Weapon Equipped] Attack Damage +8%",
                    condition = new ChainSynergyCondition
                    {
                        targetSeriesId = SeriesId,
                        measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                        requiredChainLength = 2
                    },
                    effects = new List<RelicEffectBase>
                    {
                        new AfterimageSetBonusEffect
                        {
                            attackDamageBonus = 0.08f,
                            attackSpeedBonus = 0f
                        }
                    }
                },
                new RelicEffectModule
                {
                    description_KR = "[근접 무기 장착 시] 공격력 +12%, 공격 속도 +8%",
                    description_EN = "[Melee Weapon Equipped] Attack Damage +12%, Attack Speed +8%",
                    condition = new ChainSynergyCondition
                    {
                        targetSeriesId = SeriesId,
                        measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                        requiredChainLength = 4
                    },
                    effects = new List<RelicEffectBase>
                    {
                        new AfterimageSetBonusEffect
                        {
                            attackDamageBonus = 0.12f,
                            attackSpeedBonus = 0.08f
                        }
                    }
                },
                new RelicEffectModule
                {
                    description_KR = "[근접 무기 장착 시] 공격력 +18%, 공격 속도 +12%",
                    description_EN = "[Melee Weapon Equipped] Attack Damage +18%, Attack Speed +12%",
                    condition = new ChainSynergyCondition
                    {
                        targetSeriesId = SeriesId,
                        measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                        requiredChainLength = 6
                    },
                    effects = new List<RelicEffectBase>
                    {
                        new AfterimageSetBonusEffect
                        {
                            attackDamageBonus = 0.18f,
                            attackSpeedBonus = 0.12f
                        }
                    }
                }
            };
            EditorUtility.SetDirty(setData);

            // 3. 신규 유물 2종 생성/갱신 및 DB/현지화 등록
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
            RegisterSetLocalization(localizationCollection, setData);

            var createdOrUpdated = new List<string>();
            foreach (NewRelicSpec spec in NewRelicSpecs)
            {
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(spec.SpritePath);
                if (icon == null)
                {
                    throw new InvalidOperationException("스프라이트 로드 실패: " + spec.SpritePath);
                }

                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(spec.AssetPath);
                if (relic == null)
                {
                    relic = ScriptableObject.CreateInstance<RelicData>();
                    AssetDatabase.CreateAsset(relic, spec.AssetPath);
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
                relic.synergySeriesId = SeriesId;
                relic.synergySetBonusData = setData;
                relic.unlockMilestoneID = string.Empty;
                relic.shape = new List<Vector2Int> { Vector2Int.zero };
                relic.effectModules = spec.CreateModules();

                RelicInfluencePolicy.Normalize(relic);
                EditorUtility.SetDirty(relic);

                EnsureSingleDatabaseEntry(database, relic);
                RegisterRelicLocalization(localizationCollection, relic);
                createdOrUpdated.Add(spec.Id);
            }

            // 4. 기존 세트 유물 11종 연결 (synergySeriesId, synergySetBonusData만 갱신)
            var linkedExisting = new List<string>();
            foreach (string path in ExistingSetRelicPaths)
            {
                RelicData existing = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (existing == null)
                {
                    throw new InvalidOperationException("기존 세트 유물 누락: " + path);
                }
                if (existing.synergySeriesId != SeriesId || existing.synergySetBonusData != setData)
                {
                    existing.synergySeriesId = SeriesId;
                    existing.synergySetBonusData = setData;
                    EditorUtility.SetDirty(existing);
                }
                linkedExisting.Add(existing.name);
            }

            if (localizationCollection != null && localizationCollection.SharedData != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            Debug.Log($"[AfterimageRelicSetup] 세트 1종 + 신규 {createdOrUpdated.Count}종 + 기존 {linkedExisting.Count}종 설정 완료");
        }

        // ============================================================
        // 종합 검증
        // ============================================================

        // ============================================================
        // 헬퍼
        // ============================================================

        private static bool ConfigureSpriteImporter(string assetPath)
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

        private static void EnsureSingleDatabaseEntry(RelicDatabaseSO database, RelicData relic)
        {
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
        }

        private static void RegisterRelicLocalization(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || relic == null) return;
            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                SetOrUpdateEntry(table, LocalizationKeys.RelicName(relic.relicName), isKo ? relic.koreanName : relic.EnglishName);
                SetOrUpdateEntry(table, LocalizationKeys.RelicDescription(relic.relicName), isKo ? relic.description_KR : relic.description_EN);
                EditorUtility.SetDirty(table);
            }
        }

        private static void RegisterSetLocalization(StringTableCollection collection, RelicSetBonusData setData)
        {
            if (collection == null || setData == null) return;
            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                SetOrUpdateEntry(table, LocalizationKeys.RelicSetName(setData.synergySeriesId), isKo ? setData.setName_KR : setData.setName_EN);
                SetOrUpdateEntry(table, LocalizationKeys.RelicSetDescription(setData.synergySeriesId), isKo ? setData.description_KR : setData.description_EN);
                EditorUtility.SetDirty(table);
            }
        }

        private static void SetOrUpdateEntry(StringTable table, string key, string value)
        {
            StringTableEntry existing = table.GetEntry(key);
            if (existing != null) existing.Value = value;
            else table.AddEntry(key, value);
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
