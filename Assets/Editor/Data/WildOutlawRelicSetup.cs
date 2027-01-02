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
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Nytherion.Editor
{
    public static class WildOutlawRelicSetup
    {
        public const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/WildOutlaw";
        public const string SetAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/WildOutlawSet.asset";
        public const string SpriteFolder = "Assets/Nytherion/Art/Relics/Sprites/WildOutlaw";
        public const string SetIconPath = "Assets/Nytherion/Art/UI/Relics/WildOutlawIcon.png";
        public const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        public const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        public const string OutlawWeaponPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset";
        public const string AmmoHudPrefabPath = "Assets/Prefabs/UI/HUD/OutlawAmmoHUD.prefab";
        public const string SeriesId = "WildOutlawSeries";

        private static readonly Color SetBadgeBackgroundColor = new Color(0.30f, 0.13f, 0.25f, 0.96f);
        private static readonly Color SetBadgeTextColor = new Color(0.98f, 0.96f, 0.99f, 1f);

        private sealed class RelicSpec
        {
            public readonly string Id;
            public readonly string KoreanName;
            public readonly string EnglishName;
            public readonly Rarity Rarity;
            public readonly bool BelongsToSet;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly Func<List<RelicEffectModule>> CreateModules;

            public RelicSpec(
                string id,
                string koreanName,
                string englishName,
                Rarity rarity,
                bool belongsToSet,
                string descriptionKr,
                string descriptionEn,
                Func<List<RelicEffectModule>> createModules)
            {
                Id = id;
                KoreanName = koreanName;
                EnglishName = englishName;
                Rarity = rarity;
                BelongsToSet = belongsToSet;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                CreateModules = createModules;
            }
        }

        private static List<RelicSpec> BuildSpecs(string outlawId)
        {
            return new List<RelicSpec>
            {
                new RelicSpec(
                    "Horseshoe", "말편자", "Horseshoe", Rarity.Uncommon, true,
                    "• 치명타 확률 +8%p (레벨당 +1.6%p)",
                    "• Critical Chance +8%p (+1.6%p / Lv)",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new StatRelicEffect
                        {
                            statModifiers = new List<StatModifier>
                            {
                                new StatModifier
                                {
                                    stat = StatType.CritChance,
                                    value = 0.08f,
                                    valuePerLevel = 0.016f,
                                    isPercentage = false
                                }
                            }
                        })
                    }),
                new RelicSpec(
                    "Bandana", "두건", "Bandana", Rarity.Uncommon, true,
                    "• 이동 속도 +8% (레벨당 +1.5%)\n[무법자 장착 시]\n• 공격력 +8% (레벨당 +1.6%)",
                    "• Move Speed +8% (+1.5% / Lv)\n[Outlaw Equipped]\n• Attack +8% (+1.6% / Lv)",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new StatRelicEffect
                        {
                            statModifiers = new List<StatModifier>
                            {
                                new StatModifier
                                {
                                    stat = StatType.MoveSpeed,
                                    value = 0.08f,
                                    valuePerLevel = 0.015f,
                                    isPercentage = true
                                }
                            }
                        }),
                        CreateModule(
                            new WeaponIdCondition
                            {
                                requiredWeaponIds = new List<string> { outlawId }
                            },
                            new StatRelicEffect
                            {
                                statModifiers = new List<StatModifier>
                                {
                                    new StatModifier
                                    {
                                        stat = StatType.RangedDamage,
                                        value = 0.08f,
                                        valuePerLevel = 0.016f,
                                        isPercentage = true
                                    }
                                }
                            })
                    }),
                new RelicSpec(
                    "WhiskeyBottle", "위스키 병", "Whiskey Bottle", Rarity.Uncommon, true,
                    "[무법자 장착 시]\n• 재장전 완료 시 최대 체력의 2% 회복 (레벨당 +0.4%, 채운 탄 수에 비례)",
                    "[Outlaw Equipped]\n• Restores 2% Max HP on reload completion (+0.4% / Lv, scaled by rounds loaded)",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new OutlawWhiskeyBottleRelicEffect
                        {
                            baseMaxHealthHealRatio = 0.02f,
                            maxHealthHealRatioPerLevel = 0.004f
                        })
                    }),
                new RelicSpec(
                    "Holster", "총집", "Holster", Rarity.Rare, true,
                    "[무법자 장착 시]\n• 대시 시작 시 탄약 2발 장전\n• 4레벨에 3발, 7레벨에 4발로 증가",
                    "[Outlaw Equipped]\n• Loads 2 rounds when starting a dash\n• Increases to 3 rounds at Lv 4 and 4 rounds at Lv 7",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new OutlawHolsterRelicEffect
                        {
                            ammoLoadedByLevel = new[] { 2, 2, 2, 3, 3, 3, 4 }
                        })
                    }),
                new RelicSpec(
                    "CowboyHat", "카우보이 모자", "Cowboy Hat", Rarity.Rare, true,
                    "[무법자 장착 시]\n• 가득 찬 탄창의 첫 발 피해 +50% (레벨당 +10%)",
                    "[Outlaw Equipped]\n• First shot from a full magazine deals +50% damage (+10% / Lv)",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new OutlawCowboyHatRelicEffect
                        {
                            baseFirstShotDamageBonus = 0.50f,
                            firstShotDamageBonusPerLevel = 0.10f
                        })
                    }),
                new RelicSpec(
                    "Poncho", "판초", "Poncho", Rarity.Rare, true,
                    "[무법자 장착 시]\n• 재장전 중 받는 피해 -20% (레벨당 -3%, 최대 50%)",
                    "[Outlaw Equipped]\n• Damage taken while reloading -20% (-3% / Lv, max 50%)",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new OutlawPonchoRelicEffect
                        {
                            baseDamageReduction = 0.20f,
                            damageReductionPerLevel = 0.03f,
                            maxDamageReduction = 0.50f
                        })
                    }),
                new RelicSpec(
                    "Bandolier", "탄띠", "Bandolier", Rarity.Epic, true,
                    "[무법자 장착 시]\n• 탄창 크기 +2발\n• 4레벨에 +3발, 7레벨에 +4발로 증가",
                    "[Outlaw Equipped]\n• Magazine size +2 rounds\n• Increases to +3 rounds at Lv 4 and +4 rounds at Lv 7",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new OutlawBandolierRelicEffect
                        {
                            bonusMagazineSizeByLevel = new[] { 2, 2, 2, 3, 3, 3, 4 }
                        })
                    }),
                new RelicSpec(
                    "CompactDisc", "CD", "CD", Rarity.Rare, false,
                    "• 스킬 쿨타임 -10% (레벨당 -2%)",
                    "• Skill Cooldown -10% (-2% / Lv)",
                    () => new List<RelicEffectModule>
                    {
                        CreateModule(null, new StatRelicEffect
                        {
                            statModifiers = new List<StatModifier>
                            {
                                new StatModifier
                                {
                                    stat = StatType.SkillCooldown,
                                    value = -0.10f,
                                    valuePerLevel = -0.02f,
                                    isPercentage = true
                                }
                            }
                        })
                    })
            };
        }

        private static RelicEffectModule CreateModule(RelicConditionBase condition, params RelicEffectBase[] effects)
        {
            return new RelicEffectModule
            {
                condition = condition,
                effects = new List<RelicEffectBase>(effects),
                description_KR = string.Empty,
                description_EN = string.Empty
            };
        }

        [MenuItem("Tools/Nytherion/Wild Outlaw/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            EnsureFolder(RelicFolder);

            OutlawWeaponData outlawWeapon = AssetDatabase.LoadAssetAtPath<OutlawWeaponData>(OutlawWeaponPath);
            if (outlawWeapon == null || string.IsNullOrEmpty(outlawWeapon.ID))
            {
                throw new InvalidOperationException("무법자 OutlawWeaponData 또는 uniqueID 누락: " + OutlawWeaponPath);
            }

            List<RelicSpec> specs = BuildSpecs(outlawWeapon.ID);

            // 1. 아이콘 PNG 존재 확인 및 임포트 설정 적용
            var missingIcons = new List<string>();
            if (!File.Exists(SetIconPath))
            {
                missingIcons.Add("WildOutlawIcon.png");
            }
            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (!File.Exists(spritePath))
                {
                    missingIcons.Add(spec.Id + ".png");
                }
            }
            if (missingIcons.Count > 0)
            {
                throw new InvalidOperationException("아이콘 PNG 누락: " + string.Join(", ", missingIcons));
            }

            bool reimportedAny = ConfigureSpriteImporter(SetIconPath);
            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (ConfigureSpriteImporter(spritePath))
                {
                    reimportedAny = true;
                }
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

            // 2. WildOutlawSet.asset 생성/갱신
            RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
            if (setData == null)
            {
                setData = ScriptableObject.CreateInstance<RelicSetBonusData>();
                AssetDatabase.CreateAsset(setData, SetAssetPath);
            }

            setData.setName_KR = "황야의 무법자";
            setData.setName_EN = "Wild Outlaw";
            setData.statusIcon = setIcon;
            setData.badgeBackgroundColor = SetBadgeBackgroundColor;
            setData.badgeTextColor = SetBadgeTextColor;
            setData.description_KR = "무법자의 재장전과 탄창 운용을 강화합니다.";
            setData.description_EN = "Enhances Outlaw's reloading and magazine combat.";
            setData.synergySeriesId = SeriesId;
            if (setData.linkedTranscendenceEffects == null)
            {
                setData.linkedTranscendenceEffects = new List<RelicTranscendenceData>();
            }
            setData.bonusModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "무법자 재장전 시간 -20%",
                    description_EN = "Outlaw reload time -20%",
                    condition = new ChainSynergyCondition
                    {
                        targetSeriesId = SeriesId,
                        measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                        requiredChainLength = 2
                    },
                    effects = new List<RelicEffectBase>
                    {
                        new WildOutlawSetBonusEffect
                        {
                            reloadDurationReductionRatio = 0.20f,
                            reloadAttackSpeedBonus = 0f,
                            reloadAttackSpeedDuration = 0f,
                            lastShotGuaranteedCrit = false,
                            lastShotDamageBonus = 0f
                        }
                    }
                },
                new RelicEffectModule
                {
                    description_KR = "무법자 재장전 시간 -20%, 재장전 완료 시 3초간 공격 속도 +20%",
                    description_EN = "Outlaw reload time -20%, +20% attack speed for 3s on reload completion",
                    condition = new ChainSynergyCondition
                    {
                        targetSeriesId = SeriesId,
                        measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                        requiredChainLength = 4
                    },
                    effects = new List<RelicEffectBase>
                    {
                        new WildOutlawSetBonusEffect
                        {
                            reloadDurationReductionRatio = 0.20f,
                            reloadAttackSpeedBonus = 0.20f,
                            reloadAttackSpeedDuration = 3f,
                            lastShotGuaranteedCrit = false,
                            lastShotDamageBonus = 0f
                        }
                    }
                },
                new RelicEffectModule
                {
                    description_KR = "무법자 재장전 시간 -20%, 재장전 완료 시 3초간 공격 속도 +20%, 무법자 공격 피해 +20%",
                    description_EN = "Outlaw reload time -20%, +20% attack speed for 3s on reload completion, Outlaw attack damage +20%",
                    condition = new ChainSynergyCondition
                    {
                        targetSeriesId = SeriesId,
                        measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                        requiredChainLength = 6
                    },
                    effects = new List<RelicEffectBase>
                    {
                        new WildOutlawSetBonusEffect
                        {
                            reloadDurationReductionRatio = 0.20f,
                            reloadAttackSpeedBonus = 0.20f,
                            reloadAttackSpeedDuration = 3f,
                            lastShotGuaranteedCrit = false,
                            lastShotDamageBonus = 0f,
                            allShotsDamageBonus = 0.20f
                        }
                    }
                }
            };
            EditorUtility.SetDirty(setData);

            // 3. 유물 8종 생성/갱신 및 DB/현지화 등록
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
                relic.synergySeriesId = spec.BelongsToSet ? SeriesId : string.Empty;
                relic.synergySetBonusData = spec.BelongsToSet ? setData : null;
                relic.unlockMilestoneID = string.Empty;
                relic.shape = new List<Vector2Int> { Vector2Int.zero };
                relic.effectModules = spec.CreateModules();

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

                RegisterRelicLocalization(localizationCollection, relic);
                createdOrUpdated.Add(spec.Id);
            }

            if (localizationCollection != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            Debug.Log($"[WildOutlawRelicSetup] 세트 1종 + 유물 {createdOrUpdated.Count}종 설정 완료");
        }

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

        // ============================================================
        // 종합 검증
        // ============================================================

    }
}
