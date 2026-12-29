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
    [InitializeOnLoad]
    public static class WildOutlawRelicSetup
    {
        public const string OutputDir = "output/wild-outlaw";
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

        static WildOutlawRelicSetup()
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
                    CreateAssets();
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
            Directory.CreateDirectory(OutputDir);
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
                    description_KR = "무법자 재장전 시간 -20%, 재장전 완료 시 3초간 공격 속도 +20%, 마지막 탄 확정 치명타 및 피해 +100%",
                    description_EN = "Outlaw reload time -20%, +20% attack speed for 3s on reload completion, last round guaranteed crit and +100% damage",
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
                            lastShotGuaranteedCrit = true,
                            lastShotDamageBonus = 1.0f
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

            File.WriteAllText(
                OutputDir + "/setup.txt",
                $"PASS: 황야의 무법자 세트 1종 + 유물 {createdOrUpdated.Count}종 생성/갱신, 아이콘 임포트, DB·가챠·현지화 등록 완료\n" +
                string.Join(", ", createdOrUpdated));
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

        [MenuItem("Tools/Nytherion/Wild Outlaw/Validate All")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            var failures = new List<string>();
            var report = new StringBuilder();

            OutlawWeaponData outlawData = AssetDatabase.LoadAssetAtPath<OutlawWeaponData>(OutlawWeaponPath);
            Check(outlawData != null && !string.IsNullOrEmpty(outlawData.ID), "[Weapon] Outlaw.asset 로드 실패", failures);
            string outlawId = outlawData != null ? outlawData.ID : string.Empty;
            List<RelicSpec> specs = BuildSpecs(outlawId);

            // 1. 에셋 8개 + 세트 1개 + DB + 가챠 풀 + 현지화 검증
            RunSection("AssetsAndRegistration", () =>
                ValidateAssetsAndRegistration(specs, outlawId, failures, report), failures, report);

            // 2. 런타임 동작 검증 (구간별 독립 예외 처리)
            ValidateRuntimeBehaviors(outlawData, failures, report);

            // 3. 탄약 HUD 6/8/10칸 레이아웃 범위·겹침 검증
            RunSection("AmmoHudLayout", () =>
                ValidateAmmoHudLayout(failures, report), failures, report);

            string summary = failures.Count == 0
                ? "PASS: 황야의 무법자 세트 1종 + 유물 8종 전체 검증 통과"
                : $"FAIL: {failures.Count}건 실패";

            var fullOutput = new StringBuilder();
            fullOutput.AppendLine(summary);
            fullOutput.Append(report);
            if (failures.Count > 0)
            {
                fullOutput.AppendLine("--- Failures ---");
                foreach (string failure in failures)
                {
                    fullOutput.AppendLine(failure);
                }
            }

            File.WriteAllText(OutputDir + "/validation.txt", fullOutput.ToString());
            Debug.Log("[WildOutlawRelicSetup] " + summary);
        }

        private static void RunSection(string sectionName, Action body, List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            try
            {
                body();
            }
            catch (Exception ex)
            {
                failures.Add($"[{sectionName}] 예외 발생: {ex.GetType().Name}: {ex.Message}");
                Debug.LogException(ex);
            }

            int added = failures.Count - before;
            report.AppendLine($"[{sectionName}] {(added == 0 ? "PASS" : $"FAIL ({added}건)")}");
        }

        private static void ValidateAssetsAndRegistration(
            List<RelicSpec> specs,
            string outlawId,
            List<string> failures,
            StringBuilder report)
        {
            int before = failures.Count;

            RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
            Check(setData != null, "[Set] WildOutlawSet.asset 누락", failures);
            if (setData != null)
            {
                Check(setData.synergySeriesId == SeriesId, $"[Set] synergySeriesId 불일치: {setData.synergySeriesId}", failures);
                Check(setData.statusIcon != null, "[Set] statusIcon 누락", failures);
                Check(setData.bonusModules != null && setData.bonusModules.Count == 3, "[Set] bonusModules 수 오류 (기대 3)", failures);

                if (setData.bonusModules != null && setData.bonusModules.Count == 3)
                {
                    int[] expectedReq = { 2, 4, 6 };
                    for (int i = 0; i < 3; i++)
                    {
                        RelicEffectModule mod = setData.bonusModules[i];
                        ChainSynergyCondition cond = mod?.condition as ChainSynergyCondition;
                        WildOutlawSetBonusEffect fx = mod?.effects?.OfType<WildOutlawSetBonusEffect>().FirstOrDefault();
                        Check(cond != null && cond.requiredChainLength == expectedReq[i] && cond.targetSeriesId == SeriesId,
                            $"[Set] {expectedReq[i]}세트 조건 오류", failures);
                        Check(fx != null, $"[Set] {expectedReq[i]}세트 효과 누락", failures);
                        if (fx != null)
                        {
                            Check(Mathf.Approximately(fx.reloadDurationReductionRatio, 0.20f),
                                $"[Set] {expectedReq[i]}세트 재장전 감소 누적 누락", failures);
                            if (expectedReq[i] >= 4)
                            {
                                Check(Mathf.Approximately(fx.reloadAttackSpeedBonus, 0.20f) && Mathf.Approximately(fx.reloadAttackSpeedDuration, 3f),
                                    $"[Set] {expectedReq[i]}세트 공속 버프 누적 누락", failures);
                            }
                            if (expectedReq[i] == 6)
                            {
                                Check(fx.lastShotGuaranteedCrit && Mathf.Approximately(fx.lastShotDamageBonus, 1.0f),
                                    "[Set] 6세트 마지막 발 효과 누락", failures);
                            }
                        }
                    }
                }
            }

            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            Check(database != null, "[DB] RelicDatabase.asset 로드 실패", failures);

            var gachaPools = new Dictionary<Rarity, GachaPoolSO>();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>($"{GachaPoolFolder}/{rarity}_Relic.asset");
                if (pool != null) gachaPools[rarity] = pool;
            }

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (localization != null)
            {
                foreach (StringTable table in localization.StringTables)
                {
                    string code = table.LocaleIdentifier.Code;
                    if (!code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) &&
                        !code.StartsWith("en", StringComparison.OrdinalIgnoreCase)) continue;
                    Check(table.GetEntry(LocalizationKeys.RelicSetName(SeriesId)) != null, $"[Localization] 세트 이름 누락 ({code})", failures);
                    Check(table.GetEntry(LocalizationKeys.RelicSetDescription(SeriesId)) != null, $"[Localization] 세트 설명 누락 ({code})", failures);
                }
            }

            int validRelicCount = 0;
            foreach (RelicSpec spec in specs)
            {
                string path = RelicFolder + "/" + spec.Id + ".asset";
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (relic == null)
                {
                    failures.Add($"[Asset] 누락: {path}");
                    continue;
                }

                bool ok = true;
                ok &= Check(relic.relicName == spec.Id, $"[{spec.Id}] relicName 불일치", failures);
                ok &= Check(relic.koreanName == spec.KoreanName, $"[{spec.Id}] koreanName 불일치", failures);
                ok &= Check(relic.englishName == spec.EnglishName, $"[{spec.Id}] englishName 불일치", failures);
                ok &= Check(relic.rarity == spec.Rarity, $"[{spec.Id}] rarity 불일치", failures);
                ok &= Check(relic.Image != null, $"[{spec.Id}] Image 누락", failures);

                if (spec.BelongsToSet)
                {
                    ok &= Check(relic.synergySeriesId == SeriesId && relic.synergySetBonusData == setData,
                        $"[{spec.Id}] 세트 연결 오류", failures);
                }
                else
                {
                    ok &= Check(string.IsNullOrEmpty(relic.synergySeriesId) && relic.synergySetBonusData == null,
                        $"[{spec.Id}] 세트 미소속 위반", failures);
                }

                int expectedModules = spec.Id == "Bandana" ? 2 : 1;
                ok &= Check(relic.effectModules != null && relic.effectModules.Count == expectedModules,
                    $"[{spec.Id}] effectModules 수 오류 (기대 {expectedModules})", failures);
                if (relic.effectModules != null)
                {
                    foreach (RelicEffectModule mod in relic.effectModules)
                    {
                        ok &= Check(mod != null && mod.effects != null && mod.effects.Count > 0 && mod.effects.All(e => e != null),
                            $"[{spec.Id}] effect 참조 누락", failures);
                    }
                }

                if (spec.Id == "Bandana" && relic.effectModules != null && relic.effectModules.Count == 2)
                {
                    WeaponIdCondition cond = relic.effectModules[1].condition as WeaponIdCondition;
                    ok &= Check(cond != null && cond.requiredWeaponIds.Contains(outlawId),
                        "[Bandana] WeaponIdCondition(Outlaw) 누락", failures);
                }

                if (database != null)
                {
                    int dbCount = database.allRelics.Count(r => r == relic);
                    ok &= Check(dbCount == 1, $"[{spec.Id}] RelicDatabase 등록 횟수={dbCount} (기대 1)", failures);
                }

                foreach (KeyValuePair<Rarity, GachaPoolSO> pair in gachaPools)
                {
                    int poolCount = pair.Value.items != null ? pair.Value.items.Count(i => i != null && i.item == relic) : 0;
                    int expected = pair.Key == spec.Rarity ? 1 : 0;
                    ok &= Check(poolCount == expected, $"[{spec.Id}] {pair.Key}_Relic 가챠 풀 등록 횟수={poolCount} (기대 {expected})", failures);
                }

                if (localization != null)
                {
                    foreach (StringTable table in localization.StringTables)
                    {
                        string code = table.LocaleIdentifier.Code;
                        if (!code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) &&
                            !code.StartsWith("en", StringComparison.OrdinalIgnoreCase)) continue;
                        ok &= Check(table.GetEntry(LocalizationKeys.RelicName(spec.Id)) != null, $"[{spec.Id}] 현지화 이름 누락 ({code})", failures);
                        ok &= Check(table.GetEntry(LocalizationKeys.RelicDescription(spec.Id)) != null, $"[{spec.Id}] 현지화 설명 누락 ({code})", failures);
                    }
                }

                if (ok) validRelicCount++;
            }

            report.AppendLine($"  - 유물 {validRelicCount}/{specs.Count}, 세트 {(setData != null ? "OK" : "FAIL")}");
        }

        private static void ValidateRuntimeBehaviors(
            OutlawWeaponData outlawAsset,
            List<string> failures,
            StringBuilder report)
        {
            using var sceneCleanup = new EditorSceneCleanupScope();
            var cleanupObjects = new List<UnityEngine.Object>();

            try
            {
                // 임시 플레이어, EventManager, PlayerCombat, PlayerHealth, OutlawWeapon 구성
                GameObject root = new GameObject("WildOutlawValidationRoot");
                cleanupObjects.Add(root);

                EventManager eventManager = root.AddComponent<EventManager>();
                PlayerHealth playerHealth = root.AddComponent<PlayerHealth>();
                InvokeMethod(playerHealth, "Awake");
                PlayerCombat playerCombat = root.AddComponent<PlayerCombat>();
                PlayerManager playerManager = root.AddComponent<PlayerManager>();

                PlayerData basePlayerData = ScriptableObject.CreateInstance<PlayerData>();
                cleanupObjects.Add(basePlayerData);
                basePlayerData.maxHealth = 100f;
                basePlayerData.moveSpeed = 5f;
                basePlayerData.rangedDamage = 10f;
                basePlayerData.rangedSpeed = 1f;
                basePlayerData.critChance = 0f;
                basePlayerData.critDamageMultiplier = 2f;
                basePlayerData.skillCooldownMultiplier = 1f;
                basePlayerData.defense = 0f;
                basePlayerData.extraProjectiles = 0f;

                SetField(playerManager, "basePlayerData", basePlayerData);
                playerManager.currentPlayerData = ScriptableObject.Instantiate(basePlayerData);
                cleanupObjects.Add(playerManager.currentPlayerData);
                SetField(playerManager, "<playerHealth>k__BackingField", playerHealth);
                SetField(playerManager, "eventManager", eventManager);
                SetField(playerManager, "<PlayerCombat>k__BackingField", playerCombat);
                playerHealth.InitializeHealth(100f);

                OutlawWeaponData testOutlawData = ScriptableObject.Instantiate(outlawAsset);
                cleanupObjects.Add(testOutlawData);
                testOutlawData.magazineSize = 6;
                testOutlawData.reloadDuration = 1.1f;
                testOutlawData.idleReloadDelay = 1.5f;
                testOutlawData.emptyReloadDelay = 0.2f;
                testOutlawData.damage = 10f;
                testOutlawData.cooldown = 0.28f;
                testOutlawData.useStaffRecoil = false;
                testOutlawData.fireSound = null;
                testOutlawData.fireEffectPrefab = null;
                testOutlawData.hitEffectPrefab = null;
                testOutlawData.reloadBarPrefab = null;
                testOutlawData.ammoHudPrefab = null;

                GameObject weaponObj = new GameObject("TestOutlawWeapon");
                cleanupObjects.Add(weaponObj);
                weaponObj.transform.SetParent(root.transform, false);
                GameObject firePointObj = new GameObject("FirePoint");
                firePointObj.transform.SetParent(weaponObj.transform, false);

                OutlawWeapon outlawWeapon = weaponObj.AddComponent<OutlawWeapon>();
                outlawWeapon.firePoint = firePointObj.transform;
                InvokeMethod(outlawWeapon, "Awake");
                SetField(outlawWeapon, "playerManager", playerManager);
                playerCombat.currentWeapon = outlawWeapon;
                outlawWeapon.Initialize(testOutlawData);

                RelicData horseshoeAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Horseshoe.asset");
                RelicData bandanaAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Bandana.asset");
                RelicData cdAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/CompactDisc.asset");
                RelicData cowboyHatAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/CowboyHat.asset");
                RelicData whiskeyAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/WhiskeyBottle.asset");
                RelicData holsterAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Holster.asset");
                RelicData bandolierAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Bandolier.asset");
                RelicData ponchoAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Poncho.asset");
                RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
                RelicEffectBase set2 = setData.bonusModules[0].effects[0];
                RelicEffectBase set4 = setData.bonusModules[1].effects[0];
                RelicEffectBase set6 = setData.bonusModules[2].effects[0];

                // (A-B) 유물 없을 때 기준값 + 스탯 유물(Horseshoe, CompactDisc, Bandana)
                RunSection("BaselineAndStatRelics", () =>
                {
                    Check(outlawWeapon.MagazineSize == 6, $"[Baseline] 기본 탄창 크기 오류: {outlawWeapon.MagazineSize}", failures);
                    Check(Mathf.Approximately(outlawWeapon.ReloadDuration, 1.1f), $"[Baseline] 기본 재장전 시간 오류: {outlawWeapon.ReloadDuration}", failures);
                    Check(outlawWeapon.CurrentAmmo == 6, $"[Baseline] 초기 탄약 수 오류: {outlawWeapon.CurrentAmmo}", failures);

                    horseshoeAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.critChance, 0.08f),
                        $"[Horseshoe] Lv1 치명타 확률 오류: {playerManager.currentPlayerData.critChance}", failures);
                    horseshoeAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 3);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.critChance, 0.112f),
                        $"[Horseshoe] Lv3 치명타 확률 오류: {playerManager.currentPlayerData.critChance}", failures);
                    horseshoeAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 3);

                    cdAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.skillCooldownMultiplier, 0.90f),
                        $"[CompactDisc] Lv1 스킬 쿨타임 배율 오류: {playerManager.currentPlayerData.skillCooldownMultiplier}", failures);
                    cdAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 3);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.skillCooldownMultiplier, 0.86f),
                        $"[CompactDisc] Lv3 스킬 쿨타임 배율 오류: {playerManager.currentPlayerData.skillCooldownMultiplier}", failures);
                    cdAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 3);

                    Check(bandanaAsset.effectModules[1].condition.IsConditionMet(playerManager, 1),
                        "[Bandana] 무법자 장착 시 WeaponIdCondition 실패", failures);
                    bandanaAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    bandanaAsset.effectModules[1].effects[0].ApplyEffect(playerManager, 1);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.moveSpeed, 5f * 1.08f),
                        $"[Bandana] 이동 속도 오류: {playerManager.currentPlayerData.moveSpeed}", failures);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.rangedDamage, 10f * 1.08f),
                        $"[Bandana] 무법자 공격력 오류: {playerManager.currentPlayerData.rangedDamage}", failures);
                    bandanaAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 1);
                    bandanaAsset.effectModules[1].effects[0].RemoveEffect(playerManager, 1);
                }, failures, report);

                // (C) 세트 2 / 4 / 6 단계 누적 검증
                OutlawRelicRuntime runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
                RunSection("SetBonusCumulative", () =>
                {
                    set2.ApplyEffect(playerManager, 1);
                    Check(runtime != null, "[Runtime] OutlawRelicRuntime 생성 실패", failures);
                    Check(Mathf.Approximately(outlawWeapon.ReloadDuration, 1.1f * 0.8f),
                        $"[Set2] 재장전 시간 감소 오류: {outlawWeapon.ReloadDuration}", failures);
                    Check(Mathf.Approximately(runtime.ReloadAttackSpeedBonus, 0f) && !runtime.LastShotGuaranteedCrit,
                        "[Set2] 상위 단계 효과 누출", failures);
                    set2.RemoveEffect(playerManager, 1);

                    set4.ApplyEffect(playerManager, 1);
                    Check(Mathf.Approximately(outlawWeapon.ReloadDuration, 1.1f * 0.8f),
                        $"[Set4] 재장전 시간 감소 누적 누락: {outlawWeapon.ReloadDuration}", failures);
                    Check(Mathf.Approximately(runtime.ReloadAttackSpeedBonus, 0.20f) && Mathf.Approximately(runtime.ReloadAttackSpeedDuration, 3f),
                        "[Set4] 공속 버프 수치 오류", failures);
                    runtime.NotifyReloadCompleted(outlawWeapon, 2, 6);
                    Check(runtime.IsReloadAttackSpeedBuffActive && Mathf.Approximately(playerManager.currentPlayerData.rangedSpeed, 1.2f),
                        $"[Set4] 공속 버프 미적용: {playerManager.currentPlayerData.rangedSpeed}", failures);
                    runtime.Tick(2.0f);
                    Check(runtime.IsReloadAttackSpeedBuffActive && runtime.ReloadAttackSpeedRemaining <= 1.01f,
                        "[Set4] 공속 버프 경과 시간 오류", failures);
                    runtime.NotifyReloadCompleted(outlawWeapon, 1, 6);
                    Check(Mathf.Approximately(playerManager.currentPlayerData.rangedSpeed, 1.2f) && runtime.ReloadAttackSpeedRemaining >= 2.99f,
                        $"[Set4] 공속 버프 재발동 시 중첩/갱신 오류: speed={playerManager.currentPlayerData.rangedSpeed}, rem={runtime.ReloadAttackSpeedRemaining}", failures);
                    runtime.Tick(3.1f);
                    Check(!runtime.IsReloadAttackSpeedBuffActive && Mathf.Approximately(playerManager.currentPlayerData.rangedSpeed, 1.0f),
                        "[Set4] 공속 버프 만료 해제 실패", failures);
                    runtime.NotifyReloadCompleted(outlawWeapon, 1, 6);
                    playerCombat.currentWeapon = null;
                    runtime.Tick(0.01f);
                    Check(!runtime.IsReloadAttackSpeedBuffActive && Mathf.Approximately(playerManager.currentPlayerData.rangedSpeed, 1.0f),
                        "[Set4] 무기 교체 시 공속 버프 해제 실패", failures);
                    playerCombat.currentWeapon = outlawWeapon;
                    set4.RemoveEffect(playerManager, 1);

                    set6.ApplyEffect(playerManager, 1);
                    Check(Mathf.Approximately(outlawWeapon.ReloadDuration, 1.1f * 0.8f),
                        "[Set6] 2세트 효과 누적 실패", failures);
                    Check(Mathf.Approximately(runtime.ReloadAttackSpeedBonus, 0.20f),
                        "[Set6] 4세트 효과 누적 실패", failures);
                    Check(runtime.LastShotGuaranteedCrit && Mathf.Approximately(runtime.LastShotDamageBonus, 1.0f),
                        "[Set6] 6세트 효과 적용 실패", failures);
                    set6.RemoveEffect(playerManager, 1);
                }, failures, report);

                // (D) 첫 발·마지막 발 판정·배율 + 실제 OutlawWeapon.Attack 투사체 페이로드 검증
                RunSection("ShotBonusAndOutlawAttack", () =>
                {
                    cowboyHatAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    set6.ApplyEffect(playerManager, 1);
                    try
                    {
                        Check(Mathf.Approximately(runtime.EvaluateShotDamageMultiplier(true, false), 1.5f),
                            "[ShotBonus] 첫 발 배율 오류 (기대 1.5)", failures);
                        Check(Mathf.Approximately(runtime.EvaluateShotDamageMultiplier(false, false), 1.0f),
                            "[ShotBonus] 중간 발 배율 오류 (기대 1.0)", failures);
                        Check(Mathf.Approximately(runtime.EvaluateShotDamageMultiplier(false, true), 2.0f),
                            "[ShotBonus] 마지막 발 배율 오류 (기대 2.0)", failures);
                        Check(Mathf.Approximately(runtime.EvaluateShotDamageMultiplier(true, true), 2.5f),
                            "[ShotBonus] 첫 발+마지막 발 동시 합산 오류 (기대 2.5)", failures);
                        Check(runtime.ShouldGuaranteeCrit(true) && !runtime.ShouldGuaranteeCrit(false),
                            "[ShotBonus] 확정 치명타 판정 오류", failures);

                        ValidateOutlawAttackProjectiles(playerManager, outlawWeapon, testOutlawData, cleanupObjects, failures);
                    }
                    finally
                    {
                        cowboyHatAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 1);
                        set6.RemoveEffect(playerManager, 1);
                        testOutlawData.magazineSize = 6;
                        testOutlawData.projectilePrefab = null;
                        playerManager.currentPlayerData.extraProjectiles = 0f;
                        outlawWeapon.Initialize(testOutlawData);
                    }
                }, failures, report);

                // (E) 확정 치명타 및 투사체 풀 재사용 초기화 검증 (Awake/OnEnable/ReturnToPool/Configure/CopyGatePayloadTo, 직격 O, DoT X, 연쇄 X)
                RunSection("GuaranteedCritAndPoolReset", () =>
                    ValidateGuaranteedCritAndPoolReset(playerManager, eventManager, cleanupObjects, failures), failures, report);

                // (F-G) 위스키 병(재장전 완료 비율 회복 vs 취소/대시 장전 미발동) + 총집(각 장전 상태 처리)
                RunSection("ReloadCompletionAndHolster", () =>
                {
                    whiskeyAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    holsterAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1); // +2발
                    try
                    {
                        playerHealth.InitializeHealth(100f);
                        playerHealth.TakeDamage(50f); // HP 50/100
                        float hpBefore = playerHealth.CurrentHealth;
                        runtime.NotifyReloadCompleted(outlawWeapon, 3, 6);
                        Check(Mathf.Approximately(playerHealth.CurrentHealth, hpBefore + 1.0f),
                            $"[WhiskeyBottle] 비율 회복 오류: before={hpBefore}, after={playerHealth.CurrentHealth} (기대 +1.0)", failures);
                        float hpAfterFirst = playerHealth.CurrentHealth;
                        runtime.NotifyReloadCompleted(outlawWeapon, 0, 6);
                        Check(Mathf.Approximately(playerHealth.CurrentHealth, hpAfterFirst),
                            "[WhiskeyBottle] 0발 완료 시 회복되면 안 됨", failures);

                        // 1) 가득 찬 상태 -> 변화 없음
                        SetField(outlawWeapon, "currentAmmo", 6);
                        SetField(outlawWeapon, "reloadState", OutlawReloadState.Ready);
                        eventManager.TriggerPlayerDashStarted();
                        Check(outlawWeapon.CurrentAmmo == 6 && outlawWeapon.CurrentReloadState == OutlawReloadState.Ready,
                            "[Holster] 가득 찬 탄창에서 대시 시 변화 없음 실패", failures);
                        // 2) PendingEmpty 상태 (0/6)에서 대시 -> 2/6, ReloadingIdle 전환, 위스키 회복 없음
                        float hpBeforeDash = playerHealth.CurrentHealth;
                        SetField(outlawWeapon, "currentAmmo", 0);
                        SetField(outlawWeapon, "reloadState", OutlawReloadState.PendingEmpty);
                        SetField(outlawWeapon, "stateTimer", 0.1f);
                        eventManager.TriggerPlayerDashStarted();
                        Check(outlawWeapon.CurrentAmmo == 2 && outlawWeapon.CurrentReloadState == OutlawReloadState.ReloadingIdle,
                            $"[Holster] PendingEmpty 대시 전환 실패: ammo={outlawWeapon.CurrentAmmo}, state={outlawWeapon.CurrentReloadState}", failures);
                        Check(Mathf.Approximately(playerHealth.CurrentHealth, hpBeforeDash),
                            "[Holster] 대시 장전이 재장전 완료(위스키)를 발동함", failures);
                        // 3) ReloadingEmpty 상태 (0/6, progress 0.5s)에서 대시 -> 2/6, ReloadingIdle, 진행도 유지
                        SetField(outlawWeapon, "currentAmmo", 0);
                        SetField(outlawWeapon, "reloadState", OutlawReloadState.ReloadingEmpty);
                        SetField(outlawWeapon, "stateTimer", 0.5f);
                        eventManager.TriggerPlayerDashStarted();
                        float preservedTimer = (float)GetField(outlawWeapon, "stateTimer");
                        Check(outlawWeapon.CurrentAmmo == 2 &&
                              outlawWeapon.CurrentReloadState == OutlawReloadState.ReloadingIdle &&
                              Mathf.Approximately(preservedTimer, 0.5f),
                            $"[Holster] ReloadingEmpty 진행도 유지 실패: ammo={outlawWeapon.CurrentAmmo}, state={outlawWeapon.CurrentReloadState}, timer={preservedTimer}", failures);
                        // 유휴 장전 취소 -> 완료 효과 미발동
                        outlawWeapon.SetAttackHeld(true);
                        outlawWeapon.SetAttackHeld(false);
                        Check(outlawWeapon.CurrentReloadState == OutlawReloadState.Ready && Mathf.Approximately(playerHealth.CurrentHealth, hpBeforeDash),
                            "[ReloadCancel] 유휴 장전 취소 시 Ready 복귀 및 완료 효과 미발동 실패", failures);
                        // 4) 대시로 가득 참 (5/6 -> 6/6) -> Ready 복귀, 완료 효과 미발동
                        SetField(outlawWeapon, "currentAmmo", 5);
                        SetField(outlawWeapon, "reloadState", OutlawReloadState.ReloadingIdle);
                        SetField(outlawWeapon, "stateTimer", 0.4f);
                        eventManager.TriggerPlayerDashStarted();
                        Check(outlawWeapon.CurrentAmmo == 6 &&
                              outlawWeapon.CurrentReloadState == OutlawReloadState.Ready &&
                              Mathf.Approximately(playerHealth.CurrentHealth, hpBeforeDash),
                            $"[Holster] 대시로 가득 찬 경우 Ready 복귀 실패: ammo={outlawWeapon.CurrentAmmo}, state={outlawWeapon.CurrentReloadState}", failures);
                    }
                    finally
                    {
                        holsterAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 1);
                        whiskeyAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 1);
                    }
                }, failures, report);

                // (H-I) 탄띠 + 판초
                RunSection("BandolierAndPoncho", () =>
                {
                    SetField(outlawWeapon, "currentAmmo", 6);
                    SetField(outlawWeapon, "reloadState", OutlawReloadState.Ready);
                    bandolierAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1); // +2 -> 8
                    Check(outlawWeapon.MagazineSize == 8 && outlawWeapon.CurrentAmmo == 6,
                        $"[Bandolier] Lv1 장착 시 빈 칸만 추가 실패: mag={outlawWeapon.MagazineSize}, ammo={outlawWeapon.CurrentAmmo}", failures);
                    bandolierAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 4); // +3 -> 9
                    Check(outlawWeapon.MagazineSize == 9 && outlawWeapon.CurrentAmmo == 6,
                        $"[Bandolier] Lv4 탄창 크기 실패: mag={outlawWeapon.MagazineSize}", failures);
                    bandolierAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 7); // +4 -> 10
                    Check(outlawWeapon.MagazineSize == 10 && outlawWeapon.CurrentAmmo == 6,
                        $"[Bandolier] Lv7 탄창 크기 실패: mag={outlawWeapon.MagazineSize}", failures);
                    SetField(outlawWeapon, "currentAmmo", 10);
                    bandolierAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 7);
                    Check(outlawWeapon.MagazineSize == 6 && outlawWeapon.CurrentAmmo == 6,
                        $"[Bandolier] 해제 시 초과 탄 절단 실패: mag={outlawWeapon.MagazineSize}, ammo={outlawWeapon.CurrentAmmo}", failures);
                    bandolierAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    SetField(outlawWeapon, "currentAmmo", 4);
                    bandolierAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 1);
                    Check(outlawWeapon.MagazineSize == 6 && outlawWeapon.CurrentAmmo == 4,
                        $"[Bandolier] 해제 시 이하 탄 유지 실패: mag={outlawWeapon.MagazineSize}, ammo={outlawWeapon.CurrentAmmo}", failures);

                    ponchoAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1); // 20%
                    try
                    {
                        SetField(outlawWeapon, "reloadState", OutlawReloadState.Ready);
                        runtime.NotifyReloadStateChanged(outlawWeapon, OutlawReloadState.Ready);
                        Check(!runtime.IsPonchoReductionApplied, "[Poncho] Ready 상태에서 적용되면 안 됨", failures);

                        OutlawReloadState[] protectedStates = { OutlawReloadState.PendingEmpty, OutlawReloadState.ReloadingEmpty, OutlawReloadState.ReloadingIdle };
                        foreach (OutlawReloadState st in protectedStates)
                        {
                            SetField(outlawWeapon, "reloadState", st);
                            runtime.NotifyReloadStateChanged(outlawWeapon, st);
                            Check(runtime.IsPonchoReductionApplied && Mathf.Approximately(runtime.AppliedPonchoDamageMultiplier, 0.80f),
                                $"[Poncho] {st} 상태 피해 감소 미적용: applied={runtime.IsPonchoReductionApplied}, mult={runtime.AppliedPonchoDamageMultiplier}", failures);
                        }
                        playerHealth.InitializeHealth(100f);
                        playerHealth.TakeDamage(10f);
                        Check(Mathf.Approximately(playerHealth.CurrentHealth, 92f),
                            $"[Poncho] 실제 피격 감소 오류: hp={playerHealth.CurrentHealth} (기대 92)", failures);
                        ponchoAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 20);
                        Check(Mathf.Approximately(runtime.PonchoDamageReduction, 0.50f) && Mathf.Approximately(runtime.AppliedPonchoDamageMultiplier, 0.50f),
                            $"[Poncho] 상한 50% 위반: reduction={runtime.PonchoDamageReduction}", failures);
                    }
                    finally
                    {
                        ponchoAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 20);
                    }
                    Check(!runtime.IsPonchoReductionApplied, "[Poncho] 해제 후 잔류", failures);
                }, failures, report);

                // (J-K) 분신 무기 제외 + 전체 해제 후 잔류 없음 확인
                RunSection("CloneExclusionAndCleanup", () =>
                {
                    GameObject cloneObj = new GameObject("TestOutlawClone");
                    cleanupObjects.Add(cloneObj);
                    cloneObj.transform.SetParent(root.transform, false);
                    OutlawWeapon cloneWeapon = cloneObj.AddComponent<OutlawWeapon>();
                    cloneWeapon.IsCloneWeapon = true;
                    SetField(cloneWeapon, "playerManager", playerManager);
                    bandolierAsset.effectModules[0].effects[0].ApplyEffect(playerManager, 1);
                    set2.ApplyEffect(playerManager, 1);
                    try
                    {
                        cloneWeapon.Initialize(testOutlawData);
                        Check(cloneWeapon.MagazineSize == 6 && Mathf.Approximately(cloneWeapon.ReloadDuration, 1.1f),
                            $"[CloneWeapon] 분신 무기가 유물 영향을 받음: mag={cloneWeapon.MagazineSize}, reload={cloneWeapon.ReloadDuration}", failures);
                    }
                    finally
                    {
                        bandolierAsset.effectModules[0].effects[0].RemoveEffect(playerManager, 1);
                        set2.RemoveEffect(playerManager, 1);
                    }

                    Check(runtime.BonusMagazineSize == 0 &&
                          Mathf.Approximately(runtime.ReloadDurationMultiplier, 1f) &&
                          Mathf.Approximately(runtime.FirstShotDamageBonus, 0f) &&
                          Mathf.Approximately(runtime.LastShotDamageBonus, 0f) &&
                          !runtime.LastShotGuaranteedCrit &&
                          !runtime.IsReloadAttackSpeedBuffActive &&
                          !runtime.IsPonchoReductionApplied &&
                          Mathf.Approximately(playerManager.currentPlayerData.critChance, 0f) &&
                          Mathf.Approximately(playerManager.currentPlayerData.moveSpeed, 5f) &&
                          Mathf.Approximately(playerManager.currentPlayerData.rangedDamage, 10f) &&
                          Mathf.Approximately(playerManager.currentPlayerData.rangedSpeed, 1f) &&
                          Mathf.Approximately(playerManager.currentPlayerData.skillCooldownMultiplier, 1f),
                        "[Cleanup] 효과 해제 후 잔류 상태 발견", failures);
                }, failures, report);
            }
            finally
            {
                for (int i = cleanupObjects.Count - 1; i >= 0; i--)
                {
                    if (cleanupObjects[i] != null) UnityEngine.Object.DestroyImmediate(cleanupObjects[i]);
                }
            }
        }

        private static void ValidateOutlawAttackProjectiles(
            PlayerManager playerManager,
            OutlawWeapon outlawWeapon,
            OutlawWeaponData testOutlawData,
            List<UnityEngine.Object> cleanupObjects,
            List<string> failures)
        {
            ObjectPoolManager previousPool = ObjectPoolManager.Instance;
            GameObject poolObj = new GameObject("WildOutlawValidationPool");
            GameObject projTemplate = new GameObject("WildOutlawTestBullet");
            projTemplate.SetActive(false);

            try
            {
                projTemplate.AddComponent<Rigidbody2D>();
                CollisionObject templateCol = projTemplate.AddComponent<CollisionObject>();
                templateCol.poolTag = projTemplate.name;

                ObjectPoolManager tempPool = poolObj.AddComponent<ObjectPoolManager>();
                SetStaticField(typeof(ObjectPoolManager), "<Instance>k__BackingField", tempPool);
                tempPool.Initialize();
                tempPool.PrewarmPool(projTemplate, 10, 10);
                tempPool.StepPrewarm(10);

                // 편집 모드에서 풀에 사전 생성된 모든 투사체에 Awake를 호출해 실제 런타임과 동일하게 초기화한다.
                var pooledBullets = new List<CollisionObject>();
                if (tempPool.poolDictionary != null &&
                    tempPool.poolDictionary.TryGetValue(projTemplate.name, out Queue<GameObject> queue))
                {
                    foreach (GameObject bulletObj in queue)
                    {
                        CollisionObject col = bulletObj.GetComponent<CollisionObject>();
                        col.Construct(playerManager);
                        InvokeMethod(col, "Awake");
                        pooledBullets.Add(col);
                    }
                }
                Check(pooledBullets.Count == 10, $"[AttackProj] 사전 풀 투사체 수 오류: {pooledBullets.Count}", failures);

                testOutlawData.projectilePrefab = projTemplate;
                testOutlawData.magazineSize = 6;
                outlawWeapon.Initialize(testOutlawData);
                float expectedBaseDamage = testOutlawData.damage * outlawWeapon.CurrentDamageMultiplier;

                // 1) 첫 발 (6/6 -> 5/6): CowboyHat +50% -> x1.5, guaranteedCritical false
                SetField(outlawWeapon, "lastAttackTime", -100f);
                List<CollisionObject> shot1 = CaptureNewlyActiveBullets(pooledBullets, () => outlawWeapon.Attack(Vector2.right));
                Check(shot1.Count == 1 && Mathf.Approximately(shot1[0].damage, expectedBaseDamage * 1.5f) && !shot1[0].guaranteedCritical,
                    $"[AttackProj] 첫 발 투사체 오류: count={shot1.Count}, dmg={(shot1.Count > 0 ? shot1[0].damage : -1f)} (기대 {expectedBaseDamage * 1.5f}), crit={(shot1.Count > 0 && shot1[0].guaranteedCritical)}", failures);

                // 2) 첫 발이 비행 중인 상태에서 중간 발(5/6 -> 4/6) 발사: x1.0, crit false, 첫 발은 x1.5 유지
                SetField(outlawWeapon, "lastAttackTime", -100f);
                List<CollisionObject> shot2 = CaptureNewlyActiveBullets(pooledBullets, () => outlawWeapon.Attack(Vector2.right));
                Check(shot2.Count == 1 && Mathf.Approximately(shot2[0].damage, expectedBaseDamage) && !shot2[0].guaranteedCritical,
                    $"[AttackProj] 중간 발 투사체 오류: count={shot2.Count}, dmg={(shot2.Count > 0 ? shot2[0].damage : -1f)} (기대 {expectedBaseDamage})", failures);
                Check(shot1.Count == 1 && Mathf.Approximately(shot1[0].damage, expectedBaseDamage * 1.5f) && !shot1[0].guaranteedCritical,
                    "[AttackProj] 다음 발사 후 비행 중인 첫 발 투사체 값이 오염됨", failures);

                // 3) 마지막 발 (1/6 -> 0/6) + 추가 투사체 1개(총 2발): 두 발 모두 x2.0, guaranteedCritical true
                SetField(outlawWeapon, "currentAmmo", 1);
                SetField(outlawWeapon, "reloadState", OutlawReloadState.Ready);
                playerManager.currentPlayerData.extraProjectiles = 1f;
                SetField(outlawWeapon, "lastAttackTime", -100f);
                List<CollisionObject> lastShots = CaptureNewlyActiveBullets(pooledBullets, () => outlawWeapon.Attack(Vector2.right));
                Check(lastShots.Count == 2 &&
                      lastShots.All(b => Mathf.Approximately(b.damage, expectedBaseDamage * 2.0f) && b.guaranteedCritical),
                    $"[AttackProj] 마지막 발+추가 투사체 오류: count={lastShots.Count}", failures);

                // 풀 반환 후 OnEnable 재사용 시 guaranteedCritical 초기화 확인
                if (lastShots.Count > 0)
                {
                    CollisionObject reused = lastShots[0];
                    reused.ReturnToPool();
                    Check(!reused.guaranteedCritical, "[AttackProj] 실제 발사 투사체 ReturnToPool 초기화 실패", failures);
                    reused.guaranteedCritical = true;
                    InvokeMethod(reused, "OnEnable");
                    Check(!reused.guaranteedCritical, "[AttackProj] 실제 발사 투사체 OnEnable 재사용 초기화 실패", failures);
                }

                // 4) 1발 탄창(첫 발 == 마지막 발): +50% +100% = x2.5, guaranteedCritical true
                playerManager.currentPlayerData.extraProjectiles = 0f;
                testOutlawData.magazineSize = 1;
                outlawWeapon.Initialize(testOutlawData);
                SetField(outlawWeapon, "lastAttackTime", -100f);
                List<CollisionObject> singleMagShot = CaptureNewlyActiveBullets(pooledBullets, () => outlawWeapon.Attack(Vector2.right));
                Check(singleMagShot.Count == 1 &&
                      Mathf.Approximately(singleMagShot[0].damage, expectedBaseDamage * 2.5f) &&
                      singleMagShot[0].guaranteedCritical,
                    $"[AttackProj] 첫 발+마지막 발 동시 발사 오류: count={singleMagShot.Count}, dmg={(singleMagShot.Count > 0 ? singleMagShot[0].damage : -1f)} (기대 {expectedBaseDamage * 2.5f}), crit={(singleMagShot.Count > 0 && singleMagShot[0].guaranteedCritical)}", failures);
            }
            finally
            {
                SetStaticField(typeof(ObjectPoolManager), "<Instance>k__BackingField", previousPool);
                if (poolObj != null) UnityEngine.Object.DestroyImmediate(poolObj);
                if (projTemplate != null) UnityEngine.Object.DestroyImmediate(projTemplate);
            }
        }

        private static List<CollisionObject> CaptureNewlyActiveBullets(List<CollisionObject> pool, Action fireAction)
        {
            var previouslyActive = new HashSet<CollisionObject>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].gameObject.activeSelf)
                {
                    previouslyActive.Add(pool[i]);
                }
            }

            fireAction();

            var newlyActive = new List<CollisionObject>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].gameObject.activeSelf && !previouslyActive.Contains(pool[i]))
                {
                    newlyActive.Add(pool[i]);
                }
            }
            return newlyActive;
        }

        private static void ValidateGuaranteedCritAndPoolReset(
            PlayerManager playerManager,
            EventManager eventManager,
            List<UnityEngine.Object> cleanupObjects,
            List<string> failures)
        {
            // 투사체 풀 재사용 초기화 확인 (편집 모드이므로 Awake/OnEnable을 실제 런타임과 동일하게 호출)
            GameObject projObj = new GameObject("TestProj");
            cleanupObjects.Add(projObj);
            CollisionObject col = projObj.AddComponent<CollisionObject>();
            col.Construct(playerManager);
            InvokeMethod(col, "Awake");
            InvokeMethod(col, "OnEnable");

            col.guaranteedCritical = true;
            col.ReturnToPool();
            Check(!col.guaranteedCritical, "[Projectile] ReturnToPool 시 guaranteedCritical 초기화 실패", failures);

            projObj.SetActive(true);
            col.guaranteedCritical = true;
            InvokeMethod(col, "OnEnable");
            Check(!col.guaranteedCritical, "[Projectile] OnEnable 재사용 시 guaranteedCritical 초기화 실패", failures);

            col.guaranteedCritical = true;
            col.Configure(10f, null, 0f, null, CombatModifierSnapshot.Empty);
            Check(!col.guaranteedCritical, "[Projectile] Configure 재사용 시 guaranteedCritical 초기화 실패", failures);

            // 관통/게이트 복사 확인
            GameObject gateOutObj = new GameObject("TestGateOutProj");
            cleanupObjects.Add(gateOutObj);
            CollisionObject gateOut = gateOutObj.AddComponent<CollisionObject>();
            gateOut.Construct(playerManager);
            InvokeMethod(gateOut, "Awake");
            InvokeMethod(gateOut, "OnEnable");
            col.guaranteedCritical = true;
            col.CopyGatePayloadTo(gateOut);
            Check(gateOut.guaranteedCritical, "[Projectile] CopyGatePayloadTo 시 guaranteedCritical 전달 실패", failures);

            // EnemyBase 직격 확정 치명타 vs DoT vs 연쇄 피해 확인 (critChance = 0, critDamageMultiplier = 2)
            playerManager.currentPlayerData.critChance = 0f;
            playerManager.currentPlayerData.critDamageMultiplier = 2f;

            GameObject enemyObj = new GameObject("TestEnemy");
            cleanupObjects.Add(enemyObj);
            EnemyBase enemy = enemyObj.AddComponent<DummyValidationEnemy>();
            EnemyData enemyData = ScriptableObject.CreateInstance<EnemyData>();
            cleanupObjects.Add(enemyData);
            enemyData.maxHealth = 500f;
            enemy.enemyData = enemyData;
            SetField(enemy, "playerManager", playerManager);
            SetField(enemy, "eventManager", eventManager);
            SetField(enemy, "currentHealth", 500f);
            SetProperty(enemy, "MaxHealth", 500f);
            SetProperty(enemy, "isDead", false);

            int critEventCount = 0;
            bool lastEventWasCrit = false;
            float lastEventDamage = 0f;
            Action<float, bool> onCrit = (dmg, crit) =>
            {
                critEventCount++;
                lastEventWasCrit = crit;
                lastEventDamage = dmg;
            };
            eventManager.OnEnemyDamagedByPlayerWithCrit += onCrit;
            try
            {
                // 1) 직격 확정 치명타 (forceCritical = true) -> 반드시 치명타, 피해 2배
                enemy.TakeDamage(10f, false, null, Vector2.zero, true);
                Check(critEventCount == 1 && lastEventWasCrit && Mathf.Approximately(lastEventDamage, 20f),
                    $"[Crit] 직격 확정 치명타 실패: count={critEventCount}, crit={lastEventWasCrit}, dmg={lastEventDamage}", failures);

                // 2) 연쇄 피해 (isChain = true, forceCritical = true) -> 확정 치명타 미적용
                enemy.TakeDamage(10f, true, null, Vector2.zero, true);
                Check(critEventCount == 2 && !lastEventWasCrit && Mathf.Approximately(lastEventDamage, 10f),
                    $"[Crit] 연쇄 피해에 확정 치명타가 적용됨: crit={lastEventWasCrit}, dmg={lastEventDamage}", failures);

                // 3) 지속 피해 (TakeDamageOverTime) -> 확정 치명타 미적용
                enemy.TakeDamageOverTime(10f);
                Check(critEventCount == 3 && !lastEventWasCrit && Mathf.Approximately(lastEventDamage, 10f),
                    $"[Crit] 지속 피해에 확정 치명타가 적용됨: crit={lastEventWasCrit}, dmg={lastEventDamage}", failures);
            }
            finally
            {
                eventManager.OnEnemyDamagedByPlayerWithCrit -= onCrit;
            }
        }

        private sealed class DummyValidationEnemy : EnemyBase
        {
            protected override void OnEnable() { }
            protected override void OnDisable() { }
            protected override void OnDestroy() { }
        }

        private static void ValidateAmmoHudLayout(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AmmoHudPrefabPath);
            Check(prefab != null, "[HUD] OutlawAmmoHUD.prefab 로드 실패", failures);
            if (prefab == null)
            {
                report.AppendLine("[AmmoHudLayout] FAIL");
                return;
            }

            using var sceneCleanup = new EditorSceneCleanupScope();
            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                OutlawAmmoHUD hud = instance.GetComponent<OutlawAmmoHUD>();
                Check(hud != null, "[HUD] OutlawAmmoHUD 컴포넌트 누락", failures);

                RectTransform panelRoot = GetField(hud, "panelRoot") as RectTransform;
                RectTransform slotsContainer = GetField(hud, "slotsContainer") as RectTransform;
                Check(panelRoot != null && slotsContainer != null, "[HUD] panelRoot/slotsContainer 누락", failures);

                if (hud != null && panelRoot != null && slotsContainer != null)
                {
                    int[] sizes = { 6, 8, 10 };
                    float? baselineBottomY = null;

                    foreach (int size in sizes)
                    {
                        hud.SyncAmmo(Mathf.Min(6, size), size, true);
                        Check(hud.SlotCount == size, $"[HUD] {size}칸 슬롯 수 불일치: {hud.SlotCount}", failures);

                        // 기준 해상도 1920x1080, anchor (1,0), pivot (1,0) 기준 화면 좌표 계산
                        float bottomY = panelRoot.anchoredPosition.y - panelRoot.pivot.y * panelRoot.sizeDelta.y;
                        float topY = bottomY + panelRoot.sizeDelta.y;

                        if (!baselineBottomY.HasValue) baselineBottomY = bottomY;
                        Check(Mathf.Approximately(bottomY, baselineBottomY.Value),
                            $"[HUD] {size}칸에서 하단 위치 변동: {bottomY} (기준 {baselineBottomY.Value})", failures);
                        Check(bottomY >= 0f && topY <= 1080f,
                            $"[HUD] {size}칸 화면 범위 초과: bottom={bottomY}, top={topY}", failures);

                        // 슬롯 간 겹침 여부 확인 (위에서 아래로 단조 감소, 간격 >= 슬롯 높이)
                        float prevBottom = float.PositiveInfinity;
                        for (int i = 0; i < slotsContainer.childCount; i++)
                        {
                            RectTransform slotRect = slotsContainer.GetChild(i) as RectTransform;
                            float slotTop = slotRect.anchoredPosition.y;
                            float slotBottom = slotTop - slotRect.sizeDelta.y;
                            Check(slotTop <= prevBottom + 0.001f,
                                $"[HUD] {size}칸 슬롯 {i} 겹침 감지: top={slotTop}, prevBottom={prevBottom}", failures);
                            prevBottom = slotBottom;
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }

            report.AppendLine($"  - HUD 6/8/10칸 하단 고정·화면 범위·비겹침 확인 ({(failures.Count == before ? "OK" : "FAIL")})");
        }

        private static void InvokeMethod(object target, string methodName, params object[] args)
        {
            Type type = target.GetType();
            while (type != null)
            {
                MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (method != null)
                {
                    method.Invoke(target, args);
                    return;
                }
                type = type.BaseType;
            }
            throw new MissingMethodException(target.GetType().Name, methodName);
        }

        private static void SetStaticField(Type targetType, string fieldName, object value)
        {
            Type type = targetType;
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    field.SetValue(null, value);
                    return;
                }
                type = type.BaseType;
            }
            throw new MissingFieldException(targetType.Name, fieldName);
        }

        private static void SetProperty(object target, string propertyName, object value)
        {
            Type type = target.GetType();
            while (type != null)
            {
                PropertyInfo prop = type.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                MethodInfo setter = prop != null ? prop.GetSetMethod(true) : null;
                if (setter != null)
                {
                    setter.Invoke(target, new[] { value });
                    return;
                }
                type = type.BaseType;
            }
            throw new MissingMemberException(target.GetType().Name, propertyName);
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
            throw new MissingFieldException(target.GetType().Name, fieldName);
        }

        private static object GetField(object target, string fieldName)
        {
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    return field.GetValue(target);
                }
                type = type.BaseType;
            }
            throw new MissingFieldException(target.GetType().Name, fieldName);
        }

        private static bool Check(bool condition, string message, List<string> failures)
        {
            if (!condition)
            {
                failures.Add(message);
                return false;
            }
            return true;
        }
    }
}
