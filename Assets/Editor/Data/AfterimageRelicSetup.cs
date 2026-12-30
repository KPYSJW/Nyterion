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
    [InitializeOnLoad]
    public static class AfterimageRelicSetup
    {
        public const string OutputDir = "output/afterimage";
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
                })
        };

        private sealed class DummyTarget : MonoBehaviour, IDamageable
        {
            public int HitCount;
            public float TotalDamage;
            public readonly List<float> Damages = new List<float>();

            public void TakeDamage(float damage, bool isCritical = false)
            {
                HitCount++;
                TotalDamage += damage;
                Damages.Add(damage);
            }
        }

        static AfterimageRelicSetup()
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

        [MenuItem("Tools/Nytherion/Afterimage/Create Assets")]
        public static void CreateAssets()
        {
            Directory.CreateDirectory(OutputDir);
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
            setData.description_KR = "근접 공격 시 공격력을 강화하고 잔상을 남깁니다.";
            setData.description_EN = "Boosts melee attack damage and leaves damaging afterimages.";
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
                            afterimageInterval = 0,
                            afterimageDamageRatio = 0f
                        }
                    }
                },
                new RelicEffectModule
                {
                    description_KR = "[근접 무기 장착 시] 공격력 +12%, 근접 공격 3회마다 잔상이 40% 피해",
                    description_EN = "[Melee Weapon Equipped] Attack Damage +12%, every 3rd melee attack spawns a 40% damage afterimage",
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
                            afterimageInterval = 3,
                            afterimageDamageRatio = 0.40f
                        }
                    }
                },
                new RelicEffectModule
                {
                    description_KR = "[근접 무기 장착 시] 공격력 +15%, 근접 공격 2회마다 잔상이 50% 피해",
                    description_EN = "[Melee Weapon Equipped] Attack Damage +15%, every 2nd melee attack spawns a 50% damage afterimage",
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
                            attackDamageBonus = 0.15f,
                            afterimageInterval = 2,
                            afterimageDamageRatio = 0.50f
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

            File.WriteAllText(
                OutputDir + "/setup.txt",
                $"PASS: 잔상 세트 1종 + 신규 유물 {createdOrUpdated.Count}종 생성/갱신 + 기존 유물 {linkedExisting.Count}종 연결 완료\n" +
                "신규: " + string.Join(", ", createdOrUpdated) + "\n" +
                "연결: " + string.Join(", ", linkedExisting));
            Debug.Log($"[AfterimageRelicSetup] 세트 1종 + 신규 {createdOrUpdated.Count}종 + 기존 {linkedExisting.Count}종 설정 완료");
        }

        // ============================================================
        // 종합 검증
        // ============================================================

        [MenuItem("Tools/Nytherion/Afterimage/Validate All")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            var failures = new List<string>();
            var report = new StringBuilder();

            RunSection("AssetsAndRegistration", () => ValidateAssetsAndRegistration(failures, report), failures, report);
            RunSection("RuntimeLogicAndAfterimage", () => ValidateRuntimeInPreviewScene(failures, report), failures, report);

            string summary = failures.Count == 0
                ? "PASS: 잔상 세트 1종 + 신규 유물 2종 + 세트 연결 13종 + 런타임 동작 전체 검증 통과"
                : $"FAIL: {failures.Count}건 실패";

            var fullOutput = new StringBuilder();
            fullOutput.AppendLine(summary);
            fullOutput.Append(report);
            if (failures.Count > 0)
            {
                fullOutput.AppendLine("--- Failures ---");
                foreach (string failure in failures)
                {
                    fullOutput.AppendLine("- " + failure);
                }
            }

            File.WriteAllText(OutputDir + "/validation.txt", fullOutput.ToString());
            Debug.Log("[AfterimageRelicSetup] " + summary);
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

        private static void ValidateAssetsAndRegistration(List<string> failures, StringBuilder report)
        {
            RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
            Check(setData != null, "[Set] AfterimageSet.asset 누락", failures);
            if (setData != null)
            {
                Check(setData.synergySeriesId == SeriesId, $"[Set] synergySeriesId 불일치: {setData.synergySeriesId}", failures);
                Check(setData.setName_KR == "잔상" && setData.setName_EN == "Afterimage", "[Set] 세트 이름 불일치", failures);
                Check(setData.statusIcon != null, "[Set] statusIcon 누락", failures);
                Check(setData.bonusModules != null && setData.bonusModules.Count == 3, "[Set] bonusModules 수 오류 (기대 3)", failures);

                if (setData.bonusModules != null && setData.bonusModules.Count == 3)
                {
                    int[] expectedReq = { 2, 4, 6 };
                    float[] expectedDmg = { 0.08f, 0.12f, 0.15f };
                    int[] expectedInterval = { 0, 3, 2 };
                    float[] expectedRatio = { 0f, 0.40f, 0.50f };

                    for (int i = 0; i < 3; i++)
                    {
                        RelicEffectModule mod = setData.bonusModules[i];
                        ChainSynergyCondition cond = mod?.condition as ChainSynergyCondition;
                        AfterimageSetBonusEffect fx = mod?.effects?.OfType<AfterimageSetBonusEffect>().FirstOrDefault();
                        Check(cond != null &&
                              cond.targetSeriesId == SeriesId &&
                              cond.measure == ChainSynergyMeasure.EquippedSeriesRelicCount &&
                              cond.requiredChainLength == expectedReq[i],
                            $"[Set] {expectedReq[i]}세트 조건 오류", failures);
                        Check(fx != null, $"[Set] {expectedReq[i]}세트 효과 누락", failures);
                        if (fx != null)
                        {
                            CheckApprox(fx.attackDamageBonus, expectedDmg[i], $"[Set] {expectedReq[i]}세트 공격력", failures);
                            Check(fx.afterimageInterval == expectedInterval[i],
                                $"[Set] {expectedReq[i]}세트 잔상 간격={fx.afterimageInterval} (기대 {expectedInterval[i]})", failures);
                            CheckApprox(fx.afterimageDamageRatio, expectedRatio[i], $"[Set] {expectedReq[i]}세트 잔상 피해 비율", failures);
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
                Check(pool != null, $"[Gacha] 풀 누락: {rarity}_Relic.asset", failures);
                if (pool != null) gachaPools[rarity] = pool;
            }

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (localization != null && localization.StringTables != null)
            {
                foreach (StringTable table in localization.StringTables)
                {
                    if (table == null) continue;
                    string code = table.LocaleIdentifier.Code;
                    if (!code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) &&
                        !code.StartsWith("en", StringComparison.OrdinalIgnoreCase)) continue;
                    Check(table.GetEntry(LocalizationKeys.RelicSetName(SeriesId)) != null, $"[Localization] 세트 이름 누락 ({code})", failures);
                    Check(table.GetEntry(LocalizationKeys.RelicSetDescription(SeriesId)) != null, $"[Localization] 세트 설명 누락 ({code})", failures);
                }
            }

            // 신규 유물 2종 검증
            int connectedCount = 0;
            foreach (NewRelicSpec spec in NewRelicSpecs)
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(spec.AssetPath);
                Check(relic != null, $"[Asset] 누락: {spec.AssetPath}", failures);
                if (relic == null) continue;

                Check(relic.relicName == spec.Id, $"[{spec.Id}] relicName 불일치", failures);
                Check(relic.koreanName == spec.KoreanName, $"[{spec.Id}] koreanName 불일치", failures);
                Check(relic.EnglishName == spec.EnglishName, $"[{spec.Id}] englishName 불일치", failures);
                Check(relic.rarity == spec.Rarity, $"[{spec.Id}] rarity 불일치", failures);
                Check(relic.Image != null, $"[{spec.Id}] Image 누락", failures);
                Check(!relic.isDisabled && !relic.saveOnly, $"[{spec.Id}] 비활성 상태", failures);
                Check(relic.synergySeriesId == SeriesId && relic.synergySetBonusData == setData,
                    $"[{spec.Id}] 세트 연결 오류", failures);
                if (relic.synergySeriesId == SeriesId && relic.synergySetBonusData == setData) connectedCount++;

                Check(relic.effectModules != null && relic.effectModules.Count == 1, $"[{spec.Id}] effectModules 수 오류", failures);
                if (relic.effectModules != null && relic.effectModules.Count == 1)
                {
                    RelicEffectModule mod = relic.effectModules[0];
                    Check(mod.condition is MeleeWeaponCondition, $"[{spec.Id}] MeleeWeaponCondition 누락", failures);
                    Check(mod.effects != null && mod.effects.Count == 1 && mod.effects[0] != null, $"[{spec.Id}] effect 누락", failures);
                }

                if (database != null && database.allRelics != null)
                {
                    int dbCount = database.allRelics.Count(r => r == relic);
                    Check(dbCount == 1, $"[{spec.Id}] RelicDatabase 등록 횟수={dbCount} (기대 1)", failures);
                }

                foreach (KeyValuePair<Rarity, GachaPoolSO> pair in gachaPools)
                {
                    int poolCount = pair.Value.items != null ? pair.Value.items.Count(i => i != null && i.item == relic) : 0;
                    int expected = pair.Key == spec.Rarity ? 1 : 0;
                    Check(poolCount == expected, $"[{spec.Id}] {pair.Key}_Relic 가챠 풀 등록 횟수={poolCount} (기대 {expected})", failures);
                }

                if (localization != null && localization.StringTables != null)
                {
                    foreach (StringTable table in localization.StringTables)
                    {
                        if (table == null) continue;
                        string code = table.LocaleIdentifier.Code;
                        if (!code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) &&
                            !code.StartsWith("en", StringComparison.OrdinalIgnoreCase)) continue;
                        Check(table.GetEntry(LocalizationKeys.RelicName(relic.relicName)) != null, $"[{spec.Id}] 현지화 이름 누락 ({code})", failures);
                        Check(table.GetEntry(LocalizationKeys.RelicDescription(relic.relicName)) != null, $"[{spec.Id}] 현지화 설명 누락 ({code})", failures);
                    }
                }
            }

            // 기존 세트 유물 11종 연결 검증
            foreach (string path in ExistingSetRelicPaths)
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                Check(relic != null, $"[ExistingSet] 누락: {path}", failures);
                if (relic == null) continue;

                bool linked = relic.synergySeriesId == SeriesId && relic.synergySetBonusData == setData;
                Check(linked, $"[ExistingSet] 세트 미연결: {path} (series='{relic.synergySeriesId}')", failures);
                if (linked) connectedCount++;
            }
            Check(connectedCount == 13, $"[Set] 총 연결 유물 수={connectedCount} (기대 13)", failures);

            // SkillRelics/Meteorite.asset은 잔상 세트가 아니어야 함
            RelicData skillMeteorite = AssetDatabase.LoadAssetAtPath<RelicData>(SkillMeteoritePath);
            if (skillMeteorite != null)
            {
                Check(skillMeteorite.synergySeriesId != SeriesId && skillMeteorite.synergySetBonusData != setData,
                    "[Set] SkillRelics/Meteorite.asset가 잘못 연결됨", failures);
            }

            report.AppendLine($"- 세트 연결 유물: {connectedCount}/13, 신규 유물 2종 DB·가챠·현지화·참조 검사 완료");
        }

        private static void ValidateRuntimeInPreviewScene(List<string> failures, StringBuilder report)
        {
            WeaponData meleeA = AssetDatabase.LoadAssetAtPath<WeaponData>(MeleeWeaponPath);
            WeaponData meleeB = AssetDatabase.LoadAssetAtPath<WeaponData>(SecondMeleeWeaponPath);
            WeaponData ranged = AssetDatabase.LoadAssetAtPath<WeaponData>(RangedWeaponPath);
            RelicData metronomeAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Metronome.asset");
            RelicData tapeMeasureAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/TapeMeasure.asset");
            RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);

            Check(meleeA != null && meleeA.weaponPrefab != null, "[Runtime] GreatSword.asset 로드 실패", failures);
            Check(meleeB != null && meleeB.weaponPrefab != null, "[Runtime] Spear.asset 로드 실패", failures);
            Check(ranged != null && ranged.weaponPrefab != null, "[Runtime] Outlaw.asset 로드 실패", failures);
            Check(metronomeAsset != null && tapeMeasureAsset != null && setData != null, "[Runtime] 잔상/메트로놈/줄자 에셋 로드 실패", failures);
            if (meleeA == null || meleeB == null || ranged == null || metronomeAsset == null || tapeMeasureAsset == null || setData == null)
            {
                return;
            }

            using var sceneCleanup = new EditorSceneCleanupScope();
            var cleanupObjects = new List<UnityEngine.Object>();
            RelicEffectController effectController = null;

            try
            {
                // Physics2D.OverlapCircleNonAlloc은 기본 Physics2D 씬을 조회하므로 HideAndDontSave 오브젝트로 격리 좌표에서 검증합니다.
                GameObject root = new GameObject("AfterimageValidationRoot");
                root.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(root);

                GameObject weaponPointObj = new GameObject("WeaponPoint");
                weaponPointObj.hideFlags = HideFlags.HideAndDontSave;
                weaponPointObj.transform.SetParent(root.transform, false);

                GameObject meleeWeaponPointObj = new GameObject("MeleeWeaponPoint");
                meleeWeaponPointObj.hideFlags = HideFlags.HideAndDontSave;
                meleeWeaponPointObj.transform.SetParent(root.transform, false);

                PlayerCombat playerCombat = root.AddComponent<PlayerCombat>();
                SetField(playerCombat, "weaponPoint", weaponPointObj.transform);
                SetField(playerCombat, "meleeWeaponPoint", meleeWeaponPointObj.transform);
                InvokeMethod(playerCombat, "Awake");

                PlayerRelicManager playerRelicManager = root.AddComponent<PlayerRelicManager>();
                InvokeMethod(playerRelicManager, "Awake");

                PlayerManager playerManager = root.AddComponent<PlayerManager>();
                PlayerData baseData = ScriptableObject.CreateInstance<PlayerData>();
                baseData.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(baseData);
                baseData.maxHealth = 100f;
                baseData.maxMana = 100f;
                baseData.manaRegenPerSecond = 5f;
                baseData.rangedDamage = 10f;
                baseData.rangedSpeed = 1f;
                baseData.moveSpeed = 5f;
                baseData.dashSpeed = 10f;
                baseData.dashDuration = 0.2f;
                baseData.dashCooldown = 1f;
                baseData.critChance = 0f;
                baseData.critDamageMultiplier = 2f;
                baseData.skillDamageMultiplier = 1f;
                baseData.skillCooldownMultiplier = 1f;
                baseData.projectileSizeMultiplier = 1f;

                SetField(playerManager, "basePlayerData", baseData);
                playerManager.Initialize();
                if (playerManager.currentPlayerData != null)
                {
                    playerManager.currentPlayerData.hideFlags = HideFlags.HideAndDontSave;
                    cleanupObjects.Add(playerManager.currentPlayerData);
                }

                effectController = root.AddComponent<RelicEffectController>();
                InvokeMethod(effectController, "Awake");
                InvokeMethod(effectController, "Start");

                // --------------------------------------------------------
                // 1. 효과 없을 때 기존 값 유지 검증
                // --------------------------------------------------------
                EquipWeaponSafe(playerCombat, meleeA);
                ComboMeleeWeapon baselineWeapon = playerCombat.currentWeapon as ComboMeleeWeapon;
                Check(baselineWeapon != null, "[Baseline] ComboMeleeWeapon 장착 실패", failures);
                Check(playerManager.GetComponent<AfterimageRelicRuntime>() == null, "[Baseline] 유물 없을 때 AfterimageRelicRuntime 미생성 기대", failures);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage, "[Baseline] rangedDamage", failures);
                CheckApprox(playerManager.currentPlayerData.projectileSizeMultiplier, 1f, "[Baseline] projectileSizeMultiplier", failures);

                InvokeBeginStep(baselineWeapon, Vector2.right);
                float baseDamageAtStart = GetField<float>(baselineWeapon, "damageAtStart");
                float baseSizeAtStart = GetField<float>(baselineWeapon, "sizeAtStart");
                ClearCurrentStep(baselineWeapon);
                report.AppendLine($"- 효과 없을 때 기준값: damageAtStart={baseDamageAtStart:F2}, sizeAtStart={baseSizeAtStart:F2}");

                // --------------------------------------------------------
                // 2. 줄자(TapeMeasure) Lv1/Lv3 적용 및 원거리 교체/해제 검증
                // --------------------------------------------------------
                RelicData tapeClone = ScriptableObject.Instantiate(tapeMeasureAsset);
                tapeClone.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(tapeClone);

                tapeClone.level = 1;
                playerRelicManager.AddRelic(tapeClone);
                CheckApprox(playerManager.currentPlayerData.projectileSizeMultiplier, 1.15f, "[TapeMeasure] Lv1 size", failures);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage * 1.10f, "[TapeMeasure] Lv1 damage", failures);

                tapeClone.level = 3;
                effectController.ReevaluateAllConditions();
                CheckApprox(playerManager.currentPlayerData.projectileSizeMultiplier, 1.19f, "[TapeMeasure] Lv3 size", failures);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage * 1.14f, "[TapeMeasure] Lv3 damage", failures);

                EquipWeaponSafe(playerCombat, ranged);
                CheckApprox(playerManager.currentPlayerData.projectileSizeMultiplier, 1f, "[TapeMeasure] 원거리 교체 시 size 해제", failures);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage, "[TapeMeasure] 원거리 교체 시 damage 해제", failures);

                playerRelicManager.RemoveRelic(0);
                EquipWeaponSafe(playerCombat, meleeA);
                CheckApprox(playerManager.currentPlayerData.projectileSizeMultiplier, 1f, "[TapeMeasure] 해제 후 size 잔류 없음", failures);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage, "[TapeMeasure] 해제 후 damage 잔류 없음", failures);

                // --------------------------------------------------------
                // 3. 세트 2/4/6단계 공격력 % 적용·원거리 해제 및 횟수 판정 (3회/2회/4회/겹침/교체/분신)
                // --------------------------------------------------------
                AfterimageSetBonusEffect tier2 = setData.bonusModules[0].effects[0] as AfterimageSetBonusEffect;
                AfterimageSetBonusEffect tier4 = setData.bonusModules[1].effects[0] as AfterimageSetBonusEffect;
                AfterimageSetBonusEffect tier6 = setData.bonusModules[2].effects[0] as AfterimageSetBonusEffect;
                MetronomeRelicEffect metronomeFx = metronomeAsset.effectModules[0].effects[0] as MetronomeRelicEffect;

                tier2.ApplyEffect(playerManager, 1);
                AfterimageRelicRuntime runtime = playerManager.GetComponent<AfterimageRelicRuntime>();
                Check(runtime != null, "[Set] AfterimageRelicRuntime 생성 실패", failures);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage * 1.08f, "[Set] 2세트 공격력 +8%", failures);

                // 원거리 무기 교체 시 세트 공격력 즉시 해제
                EquipWeaponSafe(playerCombat, ranged);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage, "[Set] 2세트 원거리 교체 시 즉시 해제", failures);

                EquipWeaponSafe(playerCombat, meleeA);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage * 1.08f, "[Set] 2세트 근접 재장착 시 즉시 재적용", failures);

                tier2.RemoveEffect(playerManager, 1);
                tier4.ApplyEffect(playerManager, 1);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage * 1.12f, "[Set] 4세트 공격력 +12%", failures);

                // 4세트(3회마다) + 메트로놈(4회마다) 횟수 판정
                metronomeFx.ApplyEffect(playerManager, 1);
                ComboMeleeWeapon w = playerCombat.currentWeapon as ComboMeleeWeapon;

                var r1 = runtime.RegisterMeleeAttack(w);
                var r2 = runtime.RegisterMeleeAttack(w);
                var r3 = runtime.RegisterMeleeAttack(w);
                var r4 = runtime.RegisterMeleeAttack(w);
                Check(!r1.TriggerAfterimage && !r1.TriggerMetronome && r1.AttackCount == 1, "[Count] 4세트 1회 오류", failures);
                Check(!r2.TriggerAfterimage && !r2.TriggerMetronome && r2.AttackCount == 2, "[Count] 4세트 2회 오류", failures);
                Check(r3.TriggerAfterimage && Mathf.Approximately(r3.AfterimageDamageRatio, 0.40f) && !r3.TriggerMetronome, "[Count] 4세트 3회 잔상(40%) 오류", failures);
                Check(!r4.TriggerAfterimage && r4.TriggerMetronome && Mathf.Approximately(r4.MetronomeDamageMultiplier, 2.0f) && Mathf.Approximately(r4.MetronomeSizeMultiplier, 1.3f),
                    "[Count] 4세트 4회 메트로놈 오류", failures);

                // 무기 교체 시 횟수 0 리셋
                EquipWeaponSafe(playerCombat, meleeB);
                Check(runtime.MeleeAttackCount == 0, $"[Count] 무기 교체 후 횟수={runtime.MeleeAttackCount} (기대 0)", failures);

                // 분신 무기(IsCloneWeapon)는 세지도, 효과를 받지도 않음
                ComboMeleeWeapon activeW = playerCombat.currentWeapon as ComboMeleeWeapon;
                activeW.IsCloneWeapon = true;
                var cloneRes = runtime.RegisterMeleeAttack(activeW);
                Check(!cloneRes.TriggerAfterimage && !cloneRes.TriggerMetronome && runtime.MeleeAttackCount == 0,
                    "[Clone] 분신 무기 미집계·미발동 위반", failures);
                activeW.IsCloneWeapon = false;

                // 6세트(2회마다 50%) + 메트로놈(4회마다) -> 4회째 동시 발동 검증
                tier4.RemoveEffect(playerManager, 1);
                tier6.ApplyEffect(playerManager, 1);
                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage * 1.15f, "[Set] 6세트 공격력 +15%", failures);

                EquipWeaponSafe(playerCombat, meleeA);
                w = playerCombat.currentWeapon as ComboMeleeWeapon;
                var s1 = runtime.RegisterMeleeAttack(w);
                var s2 = runtime.RegisterMeleeAttack(w);
                var s3 = runtime.RegisterMeleeAttack(w);
                var s4 = runtime.RegisterMeleeAttack(w);
                Check(!s1.TriggerAfterimage && !s1.TriggerMetronome, "[Count] 6세트 1회 오류", failures);
                Check(s2.TriggerAfterimage && Mathf.Approximately(s2.AfterimageDamageRatio, 0.50f) && !s2.TriggerMetronome, "[Count] 6세트 2회 잔상(50%) 오류", failures);
                Check(!s3.TriggerAfterimage && !s3.TriggerMetronome, "[Count] 6세트 3회 오류", failures);
                Check(s4.TriggerAfterimage && Mathf.Approximately(s4.AfterimageDamageRatio, 0.50f) && s4.TriggerMetronome,
                    "[Count] 6세트 4회 메트로놈+잔상 동시 발동 실패", failures);

                // --------------------------------------------------------
                // 4. 메트로놈 배율 1회 한정 + maxSizeMultiplier 상한 뒤 곱셈 검증
                // --------------------------------------------------------
                tier6.RemoveEffect(playerManager, 1);
                metronomeFx.RemoveEffect(playerManager, 1);
                metronomeFx.ApplyEffect(playerManager, 3); // Lv3: +130% -> 2.3x damage, 1.3x size
                EquipWeaponSafe(playerCombat, meleeA);
                w = playerCombat.currentWeapon as ComboMeleeWeapon;

                // 효과 범위를 매우 크게 올려 maxSizeMultiplier 상한에 걸리게 함
                StatModifier hugeSizeMod = new StatModifier { stat = StatType.ProjectileSize, value = 5.0f, isPercentage = true };
                playerManager.AddTemporaryStatModifier(hugeSizeMod);
                float maxSizeMult = GetField<float>(w, "maxSizeMultiplier");
                float raritySize = (float)InvokeMethod(w, "GetRaritySize");
                float expectedCappedSize = raritySize * maxSizeMult;

                float dmg3 = 0f, size3 = 0f, dmg4 = 0f, size4 = 0f, dmg5 = 0f, size5 = 0f;
                for (int i = 1; i <= 5; i++)
                {
                    InvokeBeginStep(w, Vector2.right);
                    float d = GetField<float>(w, "damageAtStart");
                    float sz = GetField<float>(w, "sizeAtStart");
                    if (i == 3) { dmg3 = d; size3 = sz; }
                    else if (i == 4) { dmg4 = d; size4 = sz; }
                    else if (i == 5) { dmg5 = d; size5 = sz; }
                    ClearCurrentStep(w);
                }

                CheckApprox(size3, expectedCappedSize, "[Metronome] 3회차 상한 크기", failures);
                CheckApprox(dmg4, dmg3 * 2.30f, "[Metronome] 4회차 Lv3 피해 2.3배", failures);
                CheckApprox(size4, expectedCappedSize * 1.30f, "[Metronome] 4회차 상한 뒤 범위 1.3배", failures);
                CheckApprox(dmg5, dmg3, "[Metronome] 5회차 피해 원복 (다음 공격 잔류 없음)", failures);
                CheckApprox(size5, size3, "[Metronome] 5회차 범위 원복 (다음 공격 잔류 없음)", failures);
                playerManager.RemoveTemporaryStatModifier(hugeSizeMod);

                // --------------------------------------------------------
                // 5. 잔상 피해 비율, 재귀·횟수 증가 없음, 겹친 잔상 독립성 검증
                // --------------------------------------------------------
                metronomeFx.RemoveEffect(playerManager, 1);
                tier6.ApplyEffect(playerManager, 1); // 6세트: 2회마다 50% 잔상
                EquipWeaponSafe(playerCombat, meleeA);
                w = playerCombat.currentWeapon as ComboMeleeWeapon;

                // 테스트용 고정 Step (포즈 4틱, 틱 1에 넓은 원형 판정 1회, 틱 0에 6프레임 이펙트)
                Sprite dummySprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 32f);
                cleanupObjects.Add(dummySprite);
                var testStep = new ComboMeleeWeapon.Step
                {
                    name = "TestStep",
                    poses = new ComboMeleeWeapon.Pose[4],
                    effects = new[]
                    {
                        new ComboMeleeWeapon.EffectCue
                        {
                            tick = 0,
                            frames = new[] { dummySprite, dummySprite, dummySprite, dummySprite, dummySprite, dummySprite }
                        }
                    },
                    hits = new[]
                    {
                        new ComboMeleeWeapon.HitCue
                        {
                            tick = 1,
                            activeTicks = 2,
                            damageRatio = 1f,
                            shape = ComboMeleeWeapon.HitShape.Arc,
                            range = 64f,
                            arcAngle = 360f
                        }
                    }
                };

                // 타겟 2개 배치 (위치 A: (1000,0), 위치 B: (1010,0))
                GameObject enemyAObj = new GameObject("DummyEnemyA");
                enemyAObj.hideFlags = HideFlags.HideAndDontSave;
                enemyAObj.tag = "Enemy";
                enemyAObj.transform.position = new Vector3(1000.5f, 0f, 0f);
                enemyAObj.AddComponent<CircleCollider2D>().radius = 0.5f;
                DummyTarget enemyA = enemyAObj.AddComponent<DummyTarget>();
                cleanupObjects.Add(enemyAObj);

                GameObject enemyBObj = new GameObject("DummyEnemyB");
                enemyBObj.hideFlags = HideFlags.HideAndDontSave;
                enemyBObj.tag = "Enemy";
                enemyBObj.transform.position = new Vector3(1010.5f, 0f, 0f);
                enemyBObj.AddComponent<CircleCollider2D>().radius = 0.5f;
                DummyTarget enemyB = enemyBObj.AddComponent<DummyTarget>();
                cleanupObjects.Add(enemyBObj);

                Physics2D.SyncTransforms();

                // 공격 1 (횟수 1 -> 잔상 없음), 공격 2 (위치 (1000,0), 횟수 2 -> 잔상 A 예약)
                root.transform.position = new Vector3(1000f, 0f, 0f);
                RunStepToCompletion(w, testStep, Vector2.right);
                RunStepToCompletion(w, testStep, Vector2.right);
                float attack2Damage = GetField<float>(w, "damageAtStart");
                int enemyAHitsBeforeAfterimage = enemyA.HitCount;
                float enemyADmgBeforeAfterimage = enemyA.TotalDamage;

                // 0.05초 경과 후 플레이어를 (1010,0)으로 이동시키고 공격 3, 공격 4(잔상 B 예약) -> 두 잔상 동시 겹침!
                w.StepAfterimages(0.05f);
                root.transform.position = new Vector3(1010f, 0f, 0f);
                RunStepToCompletion(w, testStep, Vector2.right);
                RunStepToCompletion(w, testStep, Vector2.right);
                float attack4Damage = GetField<float>(w, "damageAtStart");
                int enemyBHitsBeforeAfterimage = enemyB.HitCount;
                float enemyBDmgBeforeAfterimage = enemyB.TotalDamage;

                // 플레이어를 멀리 (1050,0)으로 이동시켜 잔상이 원래 손 위치에 고정되는지 확인
                root.transform.position = new Vector3(1050f, 0f, 0f);
                int countBeforeAfterimages = runtime.MeleeAttackCount;
                Check(countBeforeAfterimages == 4, $"[Afterimage] 재생 전 공격 횟수={countBeforeAfterimages} (기대 4)", failures);

                // 0.6초 동안 1/60초 단위로 진행하여 두 잔상이 모두 완료되게 함
                for (int stepIdx = 0; stepIdx < 36; stepIdx++)
                {
                    w.StepAfterimages(1f / 60f);
                }

                int afterimageAHits = enemyA.HitCount - enemyAHitsBeforeAfterimage;
                int afterimageBHits = enemyB.HitCount - enemyBHitsBeforeAfterimage;
                float afterimageADmg = enemyA.TotalDamage - enemyADmgBeforeAfterimage;
                float afterimageBDmg = enemyB.TotalDamage - enemyBDmgBeforeAfterimage;

                Check(afterimageAHits == 1, $"[Afterimage] 잔상 A 적중 횟수={afterimageAHits} (기대 1, 위치 고정·독립성)", failures);
                Check(afterimageBHits == 1, $"[Afterimage] 잔상 B 적중 횟수={afterimageBHits} (기대 1, 겹친 잔상 독립성)", failures);
                if (afterimageAHits == 1)
                {
                    CheckApprox(afterimageADmg, attack2Damage * 0.50f, "[Afterimage] 잔상 A 피해 50%", failures);
                }
                if (afterimageBHits == 1)
                {
                    CheckApprox(afterimageBDmg, attack4Damage * 0.50f, "[Afterimage] 잔상 B 피해 50%", failures);
                }
                Check(runtime.MeleeAttackCount == countBeforeAfterimages,
                    $"[Afterimage] 잔상 재생 후 공격 횟수 변동됨: {runtime.MeleeAttackCount} (기대 {countBeforeAfterimages})", failures);

                // 6프레임 색상 팔레트 검증 (0~4 고정색 + 5 알파 감소)
                Color32 c0 = ComboMeleeWeapon.GetAfterimageColor(0, 6);
                Color32 c4 = ComboMeleeWeapon.GetAfterimageColor(4, 6);
                Color32 c5 = ComboMeleeWeapon.GetAfterimageColor(5, 6);
                Check(c0.r == 143 && c0.g == 150 && c0.b == 255 && c0.a == 215, "[Afterimage] 0프레임 색상 불일치", failures);
                Check(c4.r == 66 && c4.g == 60 && c4.b == 140 && c4.a == 90, "[Afterimage] 4프레임 색상 불일치", failures);
                Check(c5.r == 66 && c5.g == 60 && c5.b == 140 && c5.a < 90 && c5.a > 0, $"[Afterimage] 5프레임 알파 감소 오류 (a={c5.a})", failures);

                // --------------------------------------------------------
                // 5-B. 조기 종료 3종(쌍검·선풍기·대시 끊김), 프레임 밀림 미추월, 쌍검 찌르기 각도, 풀 재사용 안전성 검증
                // --------------------------------------------------------
                ValidateAfterimageEarlyTerminationAndAim(
                    root, meleeWeaponPointObj.transform, playerCombat, meleeA, runtime, dummySprite, cleanupObjects, failures);

                // --------------------------------------------------------
                // 6. Apply/Remove 반복, 비활성화 후 잔류 없음 검증
                // --------------------------------------------------------
                EquipWeaponSafe(playerCombat, meleeA);
                w = playerCombat.currentWeapon as ComboMeleeWeapon;
                for (int i = 0; i < 3; i++)
                {
                    tier6.ApplyEffect(playerManager, 1);
                    metronomeFx.ApplyEffect(playerManager, 2);
                    tier6.RemoveEffect(playerManager, 1);
                    metronomeFx.RemoveEffect(playerManager, 2);
                }

                CheckApprox(playerManager.currentPlayerData.rangedDamage, baseData.rangedDamage, "[Cleanup] 반복 해제 후 rangedDamage 잔류 없음", failures);
                Check(!runtime.IsSetAttackDamageApplied, "[Cleanup] 세트 공격력 수정자 잔류", failures);
                Check(!runtime.HasAnyActiveEffect, "[Cleanup] 활성 효과 잔류", failures);
                Check(!runtime.HasSubscribedEvents, "[Cleanup] 해제 후 이벤트 구독 잔류", failures);
                Check(runtime.MeleeAttackCount == 0, "[Cleanup] 해제 후 공격 횟수 잔류", failures);

                // 진행 중 잔상이 비활성화 시 정리되는지 확인 (편집 모드에서는 SetActive가 OnDisable을 자동 호출하지 않으므로 함께 호출)
                tier6.ApplyEffect(playerManager, 1);
                root.transform.position = new Vector3(1000f, 0f, 0f);
                RunStepToCompletion(w, testStep, Vector2.right);
                RunStepToCompletion(w, testStep, Vector2.right);
                w.gameObject.SetActive(false);
                InvokeMethod(w, "OnDisable");
                w.gameObject.SetActive(true);
                InvokeMethod(w, "OnEnable");
                int prevHits = enemyA.HitCount + enemyB.HitCount;
                for (int stepIdx = 0; stepIdx < 20; stepIdx++) w.StepAfterimages(1f / 60f);
                Check(enemyA.HitCount + enemyB.HitCount == prevHits, "[Cleanup] 비활성화 후 잔상 정리 실패", failures);
                tier6.RemoveEffect(playerManager, 1);

                report.AppendLine("- 런타임 검증 (기준값, 줄자, 2/4/6세트, 3/2/4회+겹침, 메트로놈 1회·상한, 잔상 50%·위치 고정·겹침·재귀없음, 조기종료 3종·찌르기 각도·재사용 안전, 해제 정리) 완료");
            }
            finally
            {
                if (effectController != null)
                {
                    InvokeMethod(effectController, "OnDestroy");
                }
                for (int i = cleanupObjects.Count - 1; i >= 0; i--)
                {
                    if (cleanupObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(cleanupObjects[i]);
                    }
                }
            }
        }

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

        private static void ValidateAfterimageEarlyTerminationAndAim(
            GameObject root,
            Transform aimPoint,
            PlayerCombat playerCombat,
            WeaponData meleeWeaponData,
            AfterimageRelicRuntime runtime,
            Sprite dummySprite,
            List<UnityEngine.Object> cleanupObjects,
            List<string> failures)
        {
            // 별도 위치 (1030, 0)에 타겟 배치
            root.transform.position = new Vector3(1030f, 0f, 0f);
            aimPoint.localRotation = Quaternion.identity;
            aimPoint.localScale = Vector3.one;

            GameObject targetRightObj = new GameObject("EarlyStopTargetRight");
            targetRightObj.hideFlags = HideFlags.HideAndDontSave;
            targetRightObj.tag = "Enemy";
            targetRightObj.transform.position = new Vector3(1031f, 0f, 0f);
            targetRightObj.AddComponent<CircleCollider2D>().radius = 0.4f;
            DummyTarget targetRight = targetRightObj.AddComponent<DummyTarget>();
            cleanupObjects.Add(targetRightObj);

            GameObject targetUpObj = new GameObject("FlurryTargetUp");
            targetUpObj.hideFlags = HideFlags.HideAndDontSave;
            targetUpObj.tag = "Enemy";
            targetUpObj.transform.position = new Vector3(1030f, 1f, 0f);
            targetUpObj.AddComponent<CircleCollider2D>().radius = 0.4f;
            DummyTarget targetUp = targetUpObj.AddComponent<DummyTarget>();
            cleanupObjects.Add(targetUpObj);

            Physics2D.SyncTransforms();

            // 6틱 2타 스텝: 틱 1(첫 타), 틱 4(둘째 타), 경계 틱 3에서 조기 종료 테스트용
            var twoHitStep = new ComboMeleeWeapon.Step
            {
                name = "TwoHitStep",
                poses = new ComboMeleeWeapon.Pose[6],
                effects = new[]
                {
                    new ComboMeleeWeapon.EffectCue { tick = 0, frames = new[] { dummySprite } },
                    new ComboMeleeWeapon.EffectCue { tick = 3, frames = new[] { dummySprite } }
                },
                hits = new[]
                {
                    new ComboMeleeWeapon.HitCue
                    {
                        tick = 1, activeTicks = 1, damageRatio = 1f,
                        shape = ComboMeleeWeapon.HitShape.Arc, range = 64f, arcCenter = 0f, arcAngle = 45f
                    },
                    new ComboMeleeWeapon.HitCue
                    {
                        tick = 4, activeTicks = 1, damageRatio = 1f,
                        shape = ComboMeleeWeapon.HitShape.Arc, range = 64f, arcCenter = 0f, arcAngle = 45f
                    }
                }
            };

            var dummyDashStep = new ComboMeleeWeapon.Step
            {
                name = "DummyDashStep",
                poses = new ComboMeleeWeapon.Pose[2]
            };

            // 1) 쌍검 팔찌 조기 종료: 1회 찌른 뒤 버튼 해제 -> 경계 틱 3에서 종료 -> 잔상도 1회만 적중
            EquipWeaponSafe(playerCombat, meleeWeaponData);
            ComboMeleeWeapon w = playerCombat.currentWeapon as ComboMeleeWeapon;
            SetField(w, "flurrySteps", new[] { twoHitStep });
            SetField(w, "flurryTicksPerStab", 3);
            w.SetAttackHeld(false);

            // 1회차(잔상 없음) 통과 후 2회차(6세트 잔상 발동)
            RunStepToCompletion(w, dummyDashStep, Vector2.right);
            int beforeFlurryEarly = targetRight.HitCount;
            InvokeMethod(w, "BeginFlurry", Vector2.right, 1);
            AdvanceStepUntilEnded(w);
            int origFlurryEarlyHits = targetRight.HitCount - beforeFlurryEarly;
            StepAfterimagesForSeconds(w, 0.6f);
            int afterFlurryEarlyHits = targetRight.HitCount - beforeFlurryEarly - origFlurryEarlyHits;
            Check(origFlurryEarlyHits == 1, $"[EarlyStop.Flurry] 원래 적중={origFlurryEarlyHits} (기대 1)", failures);
            Check(afterFlurryEarlyHits == 1, $"[EarlyStop.Flurry] 잔상 적중={afterFlurryEarlyHits} (기대 1, 미실행 찌르기 미발동)", failures);

            // 2) 선풍기 반 바퀴 조기 종료: 버튼 해제 -> poses.Length/2(틱 3)에서 종료 -> 잔상도 1회만 적중
            EquipWeaponSafe(playerCombat, meleeWeaponData);
            w = playerCombat.currentWeapon as ComboMeleeWeapon;
            SetField(w, "constantSpinStep", twoHitStep);
            w.SetAttackHeld(false);

            RunStepToCompletion(w, dummyDashStep, Vector2.right);
            int beforeSpinEarly = targetRight.HitCount;
            InvokeBeginStepCustom(w, twoHitStep, Vector2.right);
            AdvanceStepUntilEnded(w);
            int origSpinEarlyHits = targetRight.HitCount - beforeSpinEarly;
            StepAfterimagesForSeconds(w, 0.6f);
            int afterSpinEarlyHits = targetRight.HitCount - beforeSpinEarly - origSpinEarlyHits;
            Check(origSpinEarlyHits == 1, $"[EarlyStop.Spin] 원래 적중={origSpinEarlyHits} (기대 1)", failures);
            Check(afterSpinEarlyHits == 1, $"[EarlyStop.Spin] 잔상 적중={afterSpinEarlyHits} (기대 1, 반 바퀴 이후 미발동)", failures);

            // 3) 대시 공격이 진행 중 콤보를 틱 2에서 끊는 경우 + 프레임 밀림 미추월 검증
            EquipWeaponSafe(playerCombat, meleeWeaponData);
            w = playerCombat.currentWeapon as ComboMeleeWeapon;
            RunStepToCompletion(w, dummyDashStep, Vector2.right);

            int beforeDashCut = targetRight.HitCount;
            InvokeBeginStepCustom(w, twoHitStep, Vector2.right);
            // 틱 0, 1, 2까지만 실행 (1타만 적중, 아직 종료 전)
            AdvanceStepTicks(w, 3);
            int origDashCutHits = targetRight.HitCount - beforeDashCut;
            Check(origDashCutHits == 1, $"[EarlyStop.DashCut] 끊기기 전 원래 적중={origDashCutHits} (기대 1)", failures);

            // 프레임이 크게 밀려도(0.5초 후 다음 틱 진행) 잔상이 원래 공격(틱 2)을 앞질러 틱 4를 때리면 안 됨
            w.StepAfterimages(0.5f);
            w.StepAfterimages(1f / 60f);
            int hitsDuringHitch = targetRight.HitCount - beforeDashCut - origDashCutHits;
            Check(hitsDuringHitch == 1, $"[Afterimage.NoOvertake] 프레임 밀림 중 잔상 적중={hitsDuringHitch} (기대 1, 원래 공격 미추월)", failures);

            // 대시 공격으로 콤보를 끊음 -> 콤보 잔상은 틱 2까지만 허용되어 종료되고 틱 4는 실행되지 않음
            InvokeBeginStepCustom(w, dummyDashStep, Vector2.right);
            AdvanceStepUntilEnded(w);
            StepAfterimagesForSeconds(w, 0.6f);
            int totalAfterDashCut = targetRight.HitCount - beforeDashCut - origDashCutHits;
            Check(totalAfterDashCut == 1, $"[EarlyStop.DashCut] 대시 끊김 후 잔상 총 적중={totalAfterDashCut} (기대 1)", failures);

            // 4) 쌍검 연속 찌르기: 1타(오른쪽 0도) -> 2타(위쪽 90도) 각도 변경이 잔상에도 동일 반영되는지 검증
            EquipWeaponSafe(playerCombat, meleeWeaponData);
            w = playerCombat.currentWeapon as ComboMeleeWeapon;
            Transform actualAimPoint = w.transform.parent != null ? w.transform.parent : aimPoint;
            SetField(w, "flurrySteps", new[] { twoHitStep });
            SetField(w, "flurryTicksPerStab", 3);
            w.SetAttackHeld(true);

            RunStepToCompletion(w, dummyDashStep, Vector2.right);
            int beforeRight = targetRight.HitCount;
            int beforeUp = targetUp.HitCount;

            actualAimPoint.localRotation = Quaternion.identity;
            actualAimPoint.localScale = Vector3.one;
            InvokeMethod(w, "BeginFlurry", Vector2.right, 1);
            // 첫 찌르기(틱 0~2) 처리 후 조준을 위쪽(90도)으로 변경
            AdvanceStepTicks(w, 3);
            actualAimPoint.localRotation = Quaternion.Euler(0f, 0f, 90f);
            AdvanceStepUntilEnded(w);
            int origRight = targetRight.HitCount - beforeRight;
            int origUp = targetUp.HitCount - beforeUp;

            // 잔상 재생 전 플레이어 조준을 다시 180도로 돌려도 잔상은 기록된 0도/90도로 적중해야 함
            actualAimPoint.localRotation = Quaternion.Euler(0f, 0f, 180f);
            StepAfterimagesForSeconds(w, 0.6f);
            int afterRight = targetRight.HitCount - beforeRight - origRight;
            int afterUp = targetUp.HitCount - beforeUp - origUp;
            Check(origRight == 1 && origUp == 1, $"[FlurryAim] 원래 적중 right={origRight}, up={origUp} (기대 1, 1)", failures);
            Check(afterRight == 1 && afterUp == 1, $"[FlurryAim] 잔상 적중 right={afterRight}, up={afterUp} (기대 1, 1)", failures);
            actualAimPoint.localRotation = Quaternion.identity;
            actualAimPoint.localScale = Vector3.one;

            // 5) 풀 인스턴스 재사용 안전성: 이전 세대(stale generation)로 Finish/Record 호출 시 재사용 인스턴스가 손상되지 않음
            EquipWeaponSafe(playerCombat, meleeWeaponData);
            w = playerCombat.currentWeapon as ComboMeleeWeapon;
            RunStepToCompletion(w, dummyDashStep, Vector2.right);
            RunStepToCompletion(w, twoHitStep, Vector2.right); // 인스턴스 #1 생성(generation G1)
            StepAfterimagesForSeconds(w, 0.6f); // #1 완료 및 풀 반환

            object poolListObj = GetField<object>(w, "afterimages");
            var poolList = poolListObj as System.Collections.IList;
            Check(poolList != null && poolList.Count == 1, $"[PoolReuse] 첫 완료 후 풀 크기={poolList?.Count ?? -1} (기대 1)", failures);

            // 새 공격이 같은 인스턴스를 재사용(generation G2)
            RunStepToCompletion(w, dummyDashStep, Vector2.right);
            InvokeBeginStepCustom(w, twoHitStep, Vector2.right);
            AdvanceStepTicks(w, 2); // 틱 0, 1 처리 (sourceLastProcessedTick == 1, sourceEnded == false)
            Check(poolList != null && poolList.Count == 1, $"[PoolReuse] 재사용 후 풀 크기={poolList?.Count ?? -1} (기대 1)", failures);

            object reusedInst = poolList[0];
            int reusedGen = GetField<int>(reusedInst, "generation");
            // 이전 세대(reusedGen - 1) 상태로 강제 설정 후 FinishActiveAttackAfterimage를 호출해도 재사용 인스턴스가 닫히지 않아야 함
            SetField(w, "activeAttackAfterimageGeneration", reusedGen - 1);
            InvokeMethod(w, "FinishActiveAttackAfterimage", 0);
            bool endedByStale = GetField<bool>(reusedInst, "sourceEnded");
            int tickAfterStale = GetField<int>(reusedInst, "sourceLastProcessedTick");
            Check(!endedByStale && tickAfterStale == 1,
                $"[PoolReuse] 이전 세대 호출이 재사용 인스턴스를 수정함 (ended={endedByStale}, tick={tickAfterStale})", failures);

            // 정상 세대 복원 후 마무리
            SetField(w, "activeAttackAfterimage", reusedInst);
            SetField(w, "activeAttackAfterimageGeneration", reusedGen);
            AdvanceStepUntilEnded(w);
            StepAfterimagesForSeconds(w, 0.6f);
            aimPoint.localRotation = Quaternion.identity;
            aimPoint.localScale = Vector3.one;
        }

        private static void RunStepToCompletion(ComboMeleeWeapon weapon, ComboMeleeWeapon.Step step, Vector2 dir)
        {
            InvokeBeginStepCustom(weapon, step, dir);
            AdvanceStepUntilEnded(weapon);
        }

        private static void AdvanceStepTicks(ComboMeleeWeapon weapon, int ticks)
        {
            float dt = 1f / 30f;
            for (int i = 0; i < ticks; i++)
            {
                if (GetField<object>(weapon, "currentStep") == null) break;
                InvokeMethod(weapon, "AdvanceStep", dt);
            }
        }

        private static void AdvanceStepUntilEnded(ComboMeleeWeapon weapon)
        {
            float dt = 1f / 30f;
            for (int guard = 0; guard < 120; guard++)
            {
                if (GetField<object>(weapon, "currentStep") == null) break;
                InvokeMethod(weapon, "AdvanceStep", dt);
            }
        }

        private static void StepAfterimagesForSeconds(ComboMeleeWeapon weapon, float seconds)
        {
            int frames = Mathf.CeilToInt(seconds * 60f);
            for (int i = 0; i < frames; i++)
            {
                weapon.StepAfterimages(1f / 60f);
            }
        }

        private static void EquipWeaponSafe(PlayerCombat playerCombat, WeaponData weaponData)
        {
            if (playerCombat.currentWeapon != null)
            {
                GameObject previousObj = playerCombat.currentWeapon.gameObject;
                playerCombat.currentWeapon = null;
                UnityEngine.Object.DestroyImmediate(previousObj);
            }

            if (weaponData == null)
            {
                playerCombat.EquipWeapon(null, null);
            }
            else
            {
                playerCombat.EquipWeapon(weaponData.weaponPrefab, weaponData);
                if (playerCombat.currentWeapon != null)
                {
                    playerCombat.currentWeapon.gameObject.hideFlags = HideFlags.HideAndDontSave;
                    // 편집 모드 Instantiate는 Awake/OnEnable을 자동 호출하지 않으므로 플레이 모드와 같은 초기화를 수행합니다.
                    InvokeMethodIfExists(playerCombat.currentWeapon, "Awake");
                    InvokeMethodIfExists(playerCombat.currentWeapon, "OnEnable");
                }
            }
        }

        private static void InvokeMethodIfExists(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method != null)
            {
                method.Invoke(target, args);
            }
        }

        private static void InvokeBeginStep(ComboMeleeWeapon weapon, Vector2 dir)
        {
            ComboMeleeWeapon.Step[] steps = GetField<ComboMeleeWeapon.Step[]>(weapon, "comboSteps");
            if (steps == null || steps.Length == 0) throw new InvalidOperationException("comboSteps 비어 있음");
            InvokeBeginStepCustom(weapon, steps[0], dir);
        }

        private static void InvokeBeginStepCustom(ComboMeleeWeapon weapon, ComboMeleeWeapon.Step step, Vector2 dir)
        {
            MethodInfo method = typeof(ComboMeleeWeapon).GetMethod("BeginStep", BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(weapon, new object[] { step, dir });
        }

        private static void ClearCurrentStep(ComboMeleeWeapon weapon)
        {
            SetField(weapon, "currentStep", null);
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null) throw new MissingFieldException(target.GetType().Name, fieldName);
            field.SetValue(target, value);
        }

        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null) throw new MissingFieldException(target.GetType().Name, fieldName);
            return (T)field.GetValue(target);
        }

        private static object InvokeMethod(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method == null) throw new MissingMethodException(target.GetType().Name, methodName);
            return method.Invoke(target, args);
        }

        private static void Check(bool condition, string message, List<string> failures)
        {
            if (!condition) failures.Add(message);
        }

        private static void CheckApprox(float actual, float expected, string label, List<string> failures)
        {
            if (Mathf.Abs(actual - expected) > FloatTolerance)
            {
                failures.Add($"{label}={actual:F4} (기대 {expected:F4})");
            }
        }
    }
}
