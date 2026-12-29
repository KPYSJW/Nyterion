using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class BuildRelicsSetup
    {
        public const string OutputDir = "output/build-relics";
        public const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/BuildRelics";
        public const string SpriteFolder = "Assets/Nytherion/Art/Relics/Sprites/BuildRelics";
        public const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        public const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        public const string HatchetWeaponPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Hatchet.asset";
        public const string HammerWeaponPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Hammer.asset";
        public const string ExplosionVfxPath = "Assets/Prefabs/Gameplay/Characters/Companions/RoboPilot/RoboPilotExplosionVFX.prefab";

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

        static BuildRelicsSetup()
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

        private static List<RelicSpec> BuildSpecs(string hatchetId, string hammerId, GameObject explosionVfx)
        {
            return new List<RelicSpec>
            {
                new RelicSpec(
                    "PuzzlePiece", "퍼즐 조각", "Puzzle Piece", Rarity.Uncommon,
                    "[상하좌우 4칸 유물 배치 시]\n• 모든 능력치 +6% (레벨당 +1.2%)",
                    "[All 4 Orthogonal Slots Filled]\n• All Stats +6% (+1.2% / Lv)",
                    () => CreateModule(null, new BoardPlacementStatEffect
                    {
                        placementMode = BoardPlacementMode.AllFourOrthogonalFilled,
                        targetStat = StatType.All,
                        bonusPerUnit = 0.06f,
                        bonusPerUnitPerLevel = 0.012f,
                        isPercentage = true
                    })),
                new RelicSpec(
                    "SetSquare", "삼각자", "Set Square", Rarity.Rare,
                    "[대각선 유물 배치 시]\n• 대각선 유물 1개당 공격력 +5% (레벨당 +1%)",
                    "[Diagonal Relics]\n• Attack +5% per diagonal relic (+1% / Lv)",
                    () => CreateModule(null, new BoardPlacementStatEffect
                    {
                        placementMode = BoardPlacementMode.DiagonalAdjacentCount,
                        targetStat = StatType.RangedDamage,
                        bonusPerUnit = 0.05f,
                        bonusPerUnitPerLevel = 0.01f,
                        isPercentage = true
                    })),
                new RelicSpec(
                    "Domino", "도미노", "Domino", Rarity.Rare,
                    "[오른쪽 연속 배치 시]\n• 오른쪽으로 이어진 유물 1개당 치명타 확률 +3%p (레벨당 +0.6%p)",
                    "[Contiguous Relics to Right]\n• Critical Chance +3%p per linked relic to the right (+0.6%p / Lv)",
                    () => CreateModule(null, new BoardPlacementStatEffect
                    {
                        placementMode = BoardPlacementMode.ContiguousRightCount,
                        targetStat = StatType.CritChance,
                        bonusPerUnit = 0.03f,
                        bonusPerUnitPerLevel = 0.006f,
                        isPercentage = false
                    })),
                new RelicSpec(
                    "Honeycomb", "벌집", "Honeycomb", Rarity.Epic,
                    "[주변 8칸 유물 배치 시]\n• 주변 유물 1개당 공격 속도 +3% (레벨당 +0.5%)",
                    "[Surrounding 8 Slots]\n• Attack Speed +3% per adjacent relic (+0.5% / Lv)",
                    () => CreateModule(null, new BoardPlacementStatEffect
                    {
                        placementMode = BoardPlacementMode.SurroundingEightCount,
                        targetStat = StatType.RangedSpeed,
                        bonusPerUnit = 0.03f,
                        bonusPerUnitPerLevel = 0.005f,
                        isPercentage = true
                    })),
                new RelicSpec(
                    "PuzzleCube", "큐브", "Puzzle Cube", Rarity.Epic,
                    "[가로·세로줄 완성 시]\n• 완성된 줄 1개당 모든 능력치 +8% (레벨당 +1.5%, 최대 2줄)",
                    "[Completed Row / Column]\n• All Stats +8% per full row or column (+1.5% / Lv, up to 2)",
                    () => CreateModule(null, new BoardPlacementStatEffect
                    {
                        placementMode = BoardPlacementMode.CompletedRowAndColCount,
                        targetStat = StatType.All,
                        bonusPerUnit = 0.08f,
                        bonusPerUnitPerLevel = 0.015f,
                        isPercentage = true
                    })),
                new RelicSpec(
                    "Target", "과녁", "Target", Rarity.Uncommon,
                    "[보스 대상]\n• 보스에게 주는 피해 +12% (레벨당 +2.4%)",
                    "[Against Bosses]\n• Damage to bosses +12% (+2.4% / Lv)",
                    () => CreateModule(null, new ConditionalDamageBonusEffect
                    {
                        targetFilter = ConditionalDamageTargetFilter.BossOnly,
                        healthComparison = HealthRatioComparison.None,
                        healthRatioThreshold = 0f,
                        bonusDamageRatio = 0.12f,
                        bonusDamageRatioPerLevel = 0.024f
                    })),
                new RelicSpec(
                    "Shackle", "족쇄", "Shackle", Rarity.Rare,
                    "[보스전 중]\n• 방어력 +15 (레벨당 +3)",
                    "[During Boss Fight]\n• Defense +15 (+3 / Lv)",
                    () => CreateModule(null, new BossEncounterStatEffect
                    {
                        targetStat = StatType.Defense,
                        bonusValue = 15f,
                        bonusValuePerLevel = 3f,
                        isPercentage = false
                    })),
                new RelicSpec(
                    "Harpoon", "작살", "Harpoon", Rarity.Rare,
                    "[보스 체력 50% 이상]\n• 보스에게 주는 피해 +22% (레벨당 +4%)",
                    "[Boss HP 50%+]\n• Damage to bosses +22% (+4% / Lv)",
                    () => CreateModule(null, new ConditionalDamageBonusEffect
                    {
                        targetFilter = ConditionalDamageTargetFilter.BossOnly,
                        healthComparison = HealthRatioComparison.AtLeast,
                        healthRatioThreshold = 0.50f,
                        bonusDamageRatio = 0.22f,
                        bonusDamageRatioPerLevel = 0.04f
                    })),
                new RelicSpec(
                    "CrackedChessPiece", "금 간 체스말", "Cracked Chess Piece", Rarity.Epic,
                    "[보스 체력 35% 이하]\n• 보스에게 주는 피해 +40% (레벨당 +7%)",
                    "[Boss HP 35% or Less]\n• Damage to bosses +40% (+7% / Lv)",
                    () => CreateModule(null, new ConditionalDamageBonusEffect
                    {
                        targetFilter = ConditionalDamageTargetFilter.BossOnly,
                        healthComparison = HealthRatioComparison.AtMost,
                        healthRatioThreshold = 0.35f,
                        bonusDamageRatio = 0.40f,
                        bonusDamageRatioPerLevel = 0.07f
                    })),
                new RelicSpec(
                    "Slingshot", "새총", "Slingshot", Rarity.Common,
                    "[차징 공격 시]\n• 차징 공격 피해 +10% (레벨당 +2%)",
                    "[Charged Attack]\n• Charged attack damage +10% (+2% / Lv)",
                    () => CreateModule(null, new ChargedAttackDamageEffect
                    {
                        bonusDamageRatio = 0.10f,
                        bonusDamageRatioPerLevel = 0.02f,
                        flatChargeTimeReduction = 0f
                    })),
                new RelicSpec(
                    "BoilingKettle", "주전자", "Boiling Kettle", Rarity.Uncommon,
                    "[차징 공격 시]\n• 차징 공격 피해 +12% (레벨당 +2.4%)\n• 차징 시간 -6%",
                    "[Charged Attack]\n• Charged attack damage +12% (+2.4% / Lv)\n• Charge time -6%",
                    () => CreateModule(null, new ChargedAttackDamageEffect
                    {
                        bonusDamageRatio = 0.12f,
                        bonusDamageRatioPerLevel = 0.024f,
                        flatChargeTimeReduction = 0.06f
                    })),
                new RelicSpec(
                    "Balloon", "풍선", "Balloon", Rarity.Rare,
                    "[차징 공격 시]\n• 충전 비율에 비례해 효과 범위 최대 +30% (레벨당 +5%)",
                    "[Charged Attack]\n• Area of Effect up to +30% by charge ratio (+5% / Lv)",
                    () => CreateModule(null, new ChargedAttackSizeEffect
                    {
                        maxSizeBonusRatio = 0.30f,
                        maxSizeBonusRatioPerLevel = 0.05f
                    })),
                new RelicSpec(
                    "SodaCan", "탄산음료", "Soda Can", Rarity.Rare,
                    "[대시 시]\n• 1스택 획득 (최대 3중첩)\n• 다음 차징 공격 시 모든 스택 소모, 스택당 피해 +15% (레벨당 +3%)",
                    "[On Dash]\n• Gain 1 stack (max 3)\n• Next charged attack consumes all stacks for +15% damage per stack (+3% / Lv)",
                    () => CreateModule(null, new DashChargeNextChargedAttackEffect
                    {
                        maxStacks = 3,
                        bonusDamageRatioPerStack = 0.15f,
                        bonusDamageRatioPerLevel = 0.03f
                    })),
                new RelicSpec(
                    "Firework", "폭죽", "Firework", Rarity.Epic,
                    "[최대 충전 적중 시]\n• 주변 다른 적에게 적중 피해의 40% 폭발 피해 (레벨당 +6%, 공격당 1회)",
                    "[Full-Charge Hit]\n• Explodes on hit for 40% of hit damage to nearby enemies (+6% / Lv, once per attack)",
                    () => CreateModule(null, new FullChargeExplosionEffect
                    {
                        explosionRadius = 2.5f,
                        explosionDamageRatio = 0.40f,
                        explosionDamageRatioPerLevel = 0.06f,
                        explosionVfxPrefab = explosionVfx
                    })),
                new RelicSpec(
                    "Stump", "그루터기", "Stump", Rarity.Rare,
                    "[손도끼·망치 장착 시]\n• 공격력 +20% (레벨당 +4%)",
                    "[Hatchet / Hammer Equipped]\n• Attack +20% (+4% / Lv)",
                    () => CreateModule(
                        new WeaponIdCondition
                        {
                            requiredWeaponIds = new List<string> { hatchetId, hammerId }
                        },
                        new StatRelicEffect
                        {
                            statModifiers = new List<StatModifier>
                            {
                                new StatModifier
                                {
                                    stat = StatType.RangedDamage,
                                    value = 0.20f,
                                    valuePerLevel = 0.04f,
                                    isPercentage = true
                                }
                            }
                        })),
                new RelicSpec(
                    "BlackLetter", "검은 편지", "Black Letter", Rarity.Rare,
                    "[저주 대상]\n• 저주 상태의 적에게 치명타 확률 +15%p (레벨당 +3%p)",
                    "[Against Cursed Enemies]\n• Critical Chance +15%p against cursed enemies (+3%p / Lv)",
                    () => CreateModule(null, new CursedTargetCritEffect
                    {
                        critChanceBonus = 0.15f,
                        critChanceBonusPerLevel = 0.03f
                    })),
                new RelicSpec(
                    "ShamanBells", "무당방울", "Shaman Bells", Rarity.Epic,
                    "[저주 대상 8회 적중 시]\n• 주변 저주 걸린 적 모두에게 공격력의 80% 피해 (레벨당 +10%)",
                    "[Every 8 Direct Hits on Cursed]\n• Deals 80% Attack damage to all cursed enemies within radius 5 (+10% / Lv)",
                    () => CreateModule(null, new CursedHitCountPulseEffect
                    {
                        hitsRequired = 8,
                        pulseRadius = 5f,
                        attackDamageRatio = 0.80f,
                        attackDamageRatioPerLevel = 0.10f
                    })),
                new RelicSpec(
                    "Raven", "까마귀", "Raven", Rarity.Rare,
                    "[어둠 장비]\n• 체력 30% 이하인 적에게 주는 피해 +25% (레벨당 +5%)",
                    "[Dark Gear]\n• Damage +25% against enemies at 30% HP or below (+5% / Lv)",
                    () => CreateModule(
                        new EquipmentTraitCondition { requiredTrait = EquipmentTrait.Demonic },
                        new ConditionalDamageBonusEffect
                        {
                            targetFilter = ConditionalDamageTargetFilter.AnyEnemy,
                            healthComparison = HealthRatioComparison.AtMost,
                            healthRatioThreshold = 0.30f,
                            bonusDamageRatio = 0.25f,
                            bonusDamageRatioPerLevel = 0.05f
                        })),
                new RelicSpec(
                    "TornFlag", "찢어진 깃발", "Torn Flag", Rarity.Epic,
                    "[잃은 체력 비례]\n• 잃은 체력 10%마다 공격력 +4% (레벨당 +0.7%, 최대 9단계)",
                    "[Missing Health]\n• Attack +4% per 10% missing HP (+0.7% / Lv, max 9 stacks)",
                    () => CreateModule(null, new MissingHealthStepsStatEffect
                    {
                        targetStat = StatType.RangedDamage,
                        missingHealthStepPercent = 10f,
                        maxSteps = 9,
                        bonusPerStep = 0.04f,
                        bonusPerStepPerLevel = 0.007f,
                        isPercentage = true
                    }))
            };
        }

        private static RelicEffectModule CreateModule(RelicConditionBase condition, params RelicEffectBase[] effects)
        {
            return new RelicEffectModule
            {
                condition = condition,
                effects = new List<RelicEffectBase>(effects)
            };
        }

        [MenuItem("Tools/Nytherion/Build Relics/Create Assets")]
        public static void CreateAssets()
        {
            Directory.CreateDirectory(OutputDir);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            EnsureFolder(RelicFolder);

            WeaponData hatchet = AssetDatabase.LoadAssetAtPath<WeaponData>(HatchetWeaponPath);
            WeaponData hammer = AssetDatabase.LoadAssetAtPath<WeaponData>(HammerWeaponPath);
            if (hatchet == null || string.IsNullOrEmpty(hatchet.ID))
            {
                throw new InvalidOperationException("손도끼 WeaponData 또는 ID 누락: " + HatchetWeaponPath);
            }
            if (hammer == null || string.IsNullOrEmpty(hammer.ID))
            {
                throw new InvalidOperationException("망치 WeaponData 또는 ID 누락: " + HammerWeaponPath);
            }

            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>(ExplosionVfxPath);
            if (explosionVfx == null)
            {
                throw new InvalidOperationException("폭발 VFX 프리팹 누락: " + ExplosionVfxPath);
            }

            List<RelicSpec> specs = BuildSpecs(hatchet.ID, hammer.ID, explosionVfx);

            // 1. 모든 아이콘 존재 여부 확인 및 임포트 설정(IcicleAwl.png.meta 기준) 적용
            var missingIcons = new List<string>();
            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (!File.Exists(spritePath))
                {
                    missingIcons.Add(spec.Id);
                }
            }
            if (missingIcons.Count > 0)
            {
                throw new InvalidOperationException("아이콘 PNG 누락 (" + missingIcons.Count + "종): " + string.Join(", ", missingIcons));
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
                // 기존에 세트(예: 잔상 세트 Stump)에 연결된 유물은 재실행 시 세트 소속을 유지합니다.
                if (string.IsNullOrEmpty(relic.synergySeriesId) && relic.synergySetBonusData == null)
                {
                    relic.synergySeriesId = string.Empty;
                    relic.synergySetBonusData = null;
                }
                relic.unlockMilestoneID = string.Empty;
                relic.shape = new List<Vector2Int> { Vector2Int.zero };

                RelicEffectModule module = spec.CreateModule();
                module.description_KR = string.Empty;
                module.description_EN = string.Empty;
                relic.effectModules = new List<RelicEffectModule> { module };

                RelicInfluencePolicy.Normalize(relic);
                EditorUtility.SetDirty(relic);

                // DB 중복 제거 후 1회 등록 보장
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

            File.WriteAllText(
                OutputDir + "/setup.txt",
                $"PASS: 신규 유물 {createdOrUpdated.Count}종 생성/갱신, 아이콘 임포트, DB·가챠·현지화 등록 완료\n" +
                string.Join(", ", createdOrUpdated));
            Debug.Log($"[BuildRelicsSetup] 신규 유물 {createdOrUpdated.Count}종 설정 완료");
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

                SetOrUpdateEntry(table, LocalizationKeys.RelicName(relic.relicName), isKo ? relic.koreanName : relic.EnglishName);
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

        [MenuItem("Tools/Nytherion/Build Relics/Validate All")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            var failures = new List<string>();
            var report = new StringBuilder();

            WeaponData hatchet = AssetDatabase.LoadAssetAtPath<WeaponData>(HatchetWeaponPath);
            WeaponData hammer = AssetDatabase.LoadAssetAtPath<WeaponData>(HammerWeaponPath);
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>(ExplosionVfxPath);
            List<RelicSpec> specs = BuildSpecs(hatchet?.ID ?? "", hammer?.ID ?? "", explosionVfx);

            // 1. 에셋, 아이콘, 효과/조건, DB, 가챠 풀, 현지화 검증
            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            Check(database != null, "RelicDatabase.asset 로드 실패", failures, report);

            var gachaPools = new Dictionary<Rarity, GachaPoolSO>();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>($"{GachaPoolFolder}/{rarity}_Relic.asset");
                if (pool != null) gachaPools[rarity] = pool;
            }

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);

            int validAssetCount = 0;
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
                ok &= Check(relic.relicName == spec.Id, $"[{spec.Id}] relicName 불일치: {relic.relicName}", failures);
                ok &= Check(relic.koreanName == spec.KoreanName, $"[{spec.Id}] koreanName 불일치: {relic.koreanName}", failures);
                ok &= Check(relic.rarity == spec.Rarity, $"[{spec.Id}] rarity 불일치: {relic.rarity}", failures);
                ok &= Check(relic.Image != null, $"[{spec.Id}] Image 누락", failures);
                ok &= Check(relic.effectModules != null && relic.effectModules.Count == 1, $"[{spec.Id}] effectModules 수 오류", failures);
                if (relic.effectModules != null && relic.effectModules.Count > 0)
                {
                    RelicEffectModule mod = relic.effectModules[0];
                    ok &= Check(mod != null && mod.effects != null && mod.effects.Count > 0 && mod.effects.All(e => e != null),
                        $"[{spec.Id}] effect 참조 누락", failures);

                    if (spec.Id == "Stump")
                    {
                        WeaponIdCondition cond = mod?.condition as WeaponIdCondition;
                        ok &= Check(cond != null && cond.requiredWeaponIds.Contains(hatchet.ID) && cond.requiredWeaponIds.Contains(hammer.ID),
                            "[Stump] WeaponIdCondition(Hatchet/Hammer) 누락", failures);
                    }
                    else if (spec.Id == "Raven")
                    {
                        EquipmentTraitCondition cond = mod?.condition as EquipmentTraitCondition;
                        ok &= Check(cond != null && cond.requiredTrait == EquipmentTrait.Demonic,
                            "[Raven] EquipmentTraitCondition(Demonic) 누락", failures);
                    }
                    else if (spec.Id == "Firework")
                    {
                        FullChargeExplosionEffect fx = mod?.effects?.OfType<FullChargeExplosionEffect>().FirstOrDefault();
                        ok &= Check(fx != null && fx.explosionVfxPrefab != null,
                            "[Firework] explosionVfxPrefab 누락", failures);
                    }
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
                        ok &= Check(table.GetEntry(LocalizationKeys.RelicName(spec.Id)) != null,
                            $"[{spec.Id}] 현지화 이름 누락 ({code})", failures);
                        ok &= Check(table.GetEntry(LocalizationKeys.RelicDescription(spec.Id)) != null,
                            $"[{spec.Id}] 현지화 설명 누락 ({code})", failures);
                    }
                }

                if (ok) validAssetCount++;
            }
            report.AppendLine($"[Assets/DB/Gacha/Localization] {validAssetCount}/{specs.Count} 통과");

            // 2. 배치 계산 로직 검사
            ValidateBoardPlacement(failures, report);

            // 3. 보스 판정 및 보스 체력 경계값·합산 검사
            ValidateBossAndConditionalDamage(failures, report);

            // 4. 충전 시간 감소, 탄산음료 스택 소모, 잃은 체력 단계, 이벤트 해제 검사
            ValidateChargeAndRuntimeLifecycle(failures, report);

            string summary = failures.Count == 0
                ? $"PASS: 전체 검증 통과 (유물 {validAssetCount}/{specs.Count}, 로직/수명주기 검증 완료)"
                : $"FAIL: {failures.Count}건 실패";
            var fullOutput = new StringBuilder();
            fullOutput.AppendLine(summary);
            fullOutput.Append(report);
            if (failures.Count > 0)
            {
                fullOutput.AppendLine("--- Failures ---");
                foreach (string failure in failures) fullOutput.AppendLine(failure);
            }

            File.WriteAllText(OutputDir + "/validation.txt", fullOutput.ToString());
            Debug.Log("[BuildRelicsSetup] " + summary);
        }

        private static void ValidateBoardPlacement(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;

            // PuzzlePiece (상하좌우 4칸)
            bool[,] grid = new bool[5, 5];
            grid[2, 2] = true;
            grid[1, 2] = grid[3, 2] = grid[2, 1] = grid[2, 3] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.AllFourOrthogonalFilled, 2, 2, 5, 5, (r, c) => grid[r, c]) == 1,
                "[Board] PuzzlePiece 4칸 충족 실패", failures);
            grid[2, 3] = false;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.AllFourOrthogonalFilled, 2, 2, 5, 5, (r, c) => grid[r, c]) == 0,
                "[Board] PuzzlePiece 3칸 비충족 실패", failures);
            // 가장자리(0,2)는 위쪽이 보드 밖이므로 항상 0
            grid[0, 2] = grid[1, 2] = grid[0, 1] = grid[0, 3] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.AllFourOrthogonalFilled, 0, 2, 5, 5, (r, c) => grid[r, c]) == 0,
                "[Board] PuzzlePiece 가장자리 보드 밖 판정 실패", failures);

            // SetSquare (대각선 4칸)
            bool[,] diag = new bool[5, 5];
            diag[1, 1] = diag[1, 3] = diag[3, 1] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.DiagonalAdjacentCount, 2, 2, 5, 5, (r, c) => diag[r, c]) == 3,
                "[Board] SetSquare 대각선 3개 판정 실패", failures);

            // Domino (오른쪽 빈칸 없이 연속, 자신 제외)
            bool[,] dom = new bool[5, 5];
            dom[2, 0] = true; // self
            dom[2, 1] = true;
            dom[2, 2] = true;
            dom[2, 3] = false; // gap
            dom[2, 4] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.ContiguousRightCount, 2, 0, 5, 5, (r, c) => dom[r, c]) == 2,
                "[Board] Domino 오른쪽 연속 2개 판정 실패", failures);
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.ContiguousRightCount, 2, 4, 5, 5, (r, c) => dom[r, c]) == 0,
                "[Board] Domino 맨 오른쪽 끝 0개 판정 실패", failures);

            // Honeycomb (주변 8칸)
            bool[,] honey = new bool[5, 5];
            for (int r = 1; r <= 3; r++)
                for (int c = 1; c <= 3; c++)
                    honey[r, c] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.SurroundingEightCount, 2, 2, 5, 5, (r, c) => honey[r, c]) == 8,
                "[Board] Honeycomb 주변 8칸 판정 실패", failures);

            // PuzzleCube (가로/세로줄 완성)
            bool[,] cube = new bool[5, 5];
            for (int c = 0; c < 5; c++) cube[2, c] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.CompletedRowAndColCount, 2, 2, 5, 5, (r, c) => cube[r, c]) == 1,
                "[Board] PuzzleCube 가로 1줄 완성 판정 실패", failures);
            for (int r = 0; r < 5; r++) cube[r, 2] = true;
            Check(BoardPlacementStatEffect.EvaluatePlacementCount(BoardPlacementMode.CompletedRowAndColCount, 2, 2, 5, 5, (r, c) => cube[r, c]) == 2,
                "[Board] PuzzleCube 가로+세로 2줄 완성 판정 실패", failures);

            report.AppendLine($"[BoardPlacement] {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidateBossAndConditionalDamage(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;

            string[] bossPrefabPaths =
            {
                "Assets/Prefabs/Characters/Enemies/Boss_Witch.prefab",
                "Assets/Prefabs/Characters/Enemies/Boss_Knight.prefab",
                "Assets/Prefabs/Characters/Enemies/Boss_DemonSlime.prefab",
                "Assets/Prefabs/Characters/Enemies/Boss_GameMaster.prefab"
            };
            foreach (string prefabPath in bossPrefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                EnemyBase enemy = prefab != null ? prefab.GetComponent<EnemyBase>() : null;
                Check(enemy != null && enemy.IsBoss, $"[Boss] IsBoss 판정 실패: {prefabPath}", failures);
            }

            // Harpoon 50% 경계
            Check(ConditionalDamageBonusRuntime.IsConditionMet(true, 0.50f, ConditionalDamageTargetFilter.BossOnly, HealthRatioComparison.AtLeast, 0.50f),
                "[BossHP] Harpoon 50% 경계(포함) 실패", failures);
            Check(!ConditionalDamageBonusRuntime.IsConditionMet(true, 0.499f, ConditionalDamageTargetFilter.BossOnly, HealthRatioComparison.AtLeast, 0.50f),
                "[BossHP] Harpoon 49.9% 경계(제외) 실패", failures);
            Check(!ConditionalDamageBonusRuntime.IsConditionMet(false, 1.0f, ConditionalDamageTargetFilter.BossOnly, HealthRatioComparison.AtLeast, 0.50f),
                "[BossHP] Harpoon 일반 적 제외 실패", failures);

            // CrackedChessPiece 35% 경계
            Check(ConditionalDamageBonusRuntime.IsConditionMet(true, 0.35f, ConditionalDamageTargetFilter.BossOnly, HealthRatioComparison.AtMost, 0.35f),
                "[BossHP] CrackedChessPiece 35% 경계(포함) 실패", failures);
            Check(!ConditionalDamageBonusRuntime.IsConditionMet(true, 0.351f, ConditionalDamageTargetFilter.BossOnly, HealthRatioComparison.AtMost, 0.35f),
                "[BossHP] CrackedChessPiece 35.1% 경계(제외) 실패", failures);

            // Raven 30% 경계
            Check(ConditionalDamageBonusRuntime.IsConditionMet(false, 0.30f, ConditionalDamageTargetFilter.AnyEnemy, HealthRatioComparison.AtMost, 0.30f),
                "[HP] Raven 30% 경계(포함) 실패", failures);
            Check(!ConditionalDamageBonusRuntime.IsConditionMet(false, 0.301f, ConditionalDamageTargetFilter.AnyEnemy, HealthRatioComparison.AtMost, 0.30f),
                "[HP] Raven 30.1% 경계(제외) 실패", failures);

            // TornFlag 단계 계산
            Check(MissingHealthStepsStatEffect.CalculateSteps(100f, 100f, 10f, 9) == 0, "[TornFlag] 100% HP=0단계 실패", failures);
            Check(MissingHealthStepsStatEffect.CalculateSteps(91f, 100f, 10f, 9) == 0, "[TornFlag] 91% HP=0단계 실패", failures);
            Check(MissingHealthStepsStatEffect.CalculateSteps(90f, 100f, 10f, 9) == 1, "[TornFlag] 90% HP=1단계 실패", failures);
            Check(MissingHealthStepsStatEffect.CalculateSteps(10f, 100f, 10f, 9) == 9, "[TornFlag] 10% HP=9단계 실패", failures);
            Check(MissingHealthStepsStatEffect.CalculateSteps(1f, 100f, 10f, 9) == 9, "[TornFlag] 1% HP=9단계 상한 실패", failures);

            report.AppendLine($"[BossAndConditionalDamage] {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static void ValidateChargeAndRuntimeLifecycle(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;

            GameObject tempRoot = new GameObject("BuildRelicsValidationTemp");
            PlayerData tempPlayerData = ScriptableObject.CreateInstance<PlayerData>();
            WeaponData tempWeaponData = ScriptableObject.CreateInstance<WeaponData>();
            try
            {
                EventManager events = tempRoot.AddComponent<EventManager>();
                PlayerManager pm = tempRoot.AddComponent<PlayerManager>();
                PlayerCombat combat = tempRoot.AddComponent<PlayerCombat>();
                GenericRangedWeapon weapon = tempRoot.AddComponent<GenericRangedWeapon>();

                tempPlayerData.maxHealth = 100f;
                tempPlayerData.rangedDamage = 20f;
                tempPlayerData.defense = 5f;
                tempPlayerData.chargeTimeReduction = 0f;
                typeof(PlayerManager).GetField("basePlayerData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.SetValue(pm, tempPlayerData);
                pm.currentPlayerData = ScriptableObject.Instantiate(tempPlayerData);
                typeof(PlayerManager).GetField("eventManager", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.SetValue(pm, events);

                tempWeaponData.maxChargeTime = 2f;
                weapon.weaponData = tempWeaponData;
                combat.currentWeapon = weapon;
                typeof(PlayerCombat).GetField("playerManager", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.SetValue(combat, pm);

                // 충전 시간 감소 검사
                Check(Mathf.Approximately(combat.GetGenericMaxChargeTime(), 2f), "[ChargeTime] 감소 0% 기대 2.0", failures);
                pm.currentPlayerData.chargeTimeReduction = 0.06f;
                Check(Mathf.Approximately(combat.GetGenericMaxChargeTime(), 1.88f), "[ChargeTime] 감소 6% 기대 1.88", failures);
                pm.currentPlayerData.chargeTimeReduction = 1f;
                Check(Mathf.Approximately(combat.GetGenericMaxChargeTime(), 0.01f), "[ChargeTime] 최소 0.01초 하한 실패", failures);

                // 조건부 피해 합산 & 해제 검사
                var targetEff = new ConditionalDamageBonusEffect { targetFilter = ConditionalDamageTargetFilter.BossOnly, bonusDamageRatio = 0.12f, bonusDamageRatioPerLevel = 0.024f };
                var harpoonEff = new ConditionalDamageBonusEffect { targetFilter = ConditionalDamageTargetFilter.BossOnly, healthComparison = HealthRatioComparison.AtLeast, healthRatioThreshold = 0.5f, bonusDamageRatio = 0.22f, bonusDamageRatioPerLevel = 0.04f };
                targetEff.ApplyEffect(pm, 1);
                targetEff.ApplyEffect(pm, 1); // 중복 적용 안전성
                harpoonEff.ApplyEffect(pm, 1);
                var condRuntime = pm.GetComponent<ConditionalDamageBonusRuntime>();
                Check(condRuntime != null && Mathf.Approximately(condRuntime.GetTotalBonusRatio(true, 0.8f), 0.34f),
                    "[ConditionalDamage] Target+Harpoon 합산 0.34 실패", failures);
                targetEff.RemoveEffect(pm, 1);
                harpoonEff.RemoveEffect(pm, 1);
                Check(condRuntime.ActiveSourceCount == 0 && Mathf.Approximately(condRuntime.GetTotalBonusRatio(true, 0.8f), 0f),
                    "[ConditionalDamage] Remove 후 잔류 보너스 있음", failures);

                // 탄산음료 스택 누적, 일반 공격 미소모, 차징 공격 일괄 소모, 해제 검사
                var soda = new DashChargeNextChargedAttackEffect { maxStacks = 3, bonusDamageRatioPerStack = 0.15f, bonusDamageRatioPerLevel = 0.03f };
                soda.ApplyEffect(pm, 1);
                soda.ApplyEffect(pm, 1); // 중복 구독 방지 검사
                var chargedRuntime = pm.GetComponent<ChargedAttackBonusRuntime>();
                events.TriggerPlayerDashStarted();
                Check(chargedRuntime.GetDashChargeStacks(soda) == 1, "[SodaCan] 대시 1회=1스택(중복 구독 없음) 실패", failures);
                events.TriggerPlayerDashStarted();
                events.TriggerPlayerDashStarted();
                events.TriggerPlayerDashStarted();
                Check(chargedRuntime.GetDashChargeStacks(soda) == 3, "[SodaCan] 최대 3스택 상한 실패", failures);

                ChargedAttackContext normalCtx = chargedRuntime.ConsumeChargedAttack(0f);
                Check(Mathf.Approximately(normalCtx.DamageMultiplier, 1f) && chargedRuntime.GetDashChargeStacks(soda) == 3,
                    "[SodaCan] 일반 공격(charge=0) 스택 미소모 실패", failures);

                ChargedAttackContext chargedCtx = chargedRuntime.ConsumeChargedAttack(0.5f);
                Check(Mathf.Approximately(chargedCtx.DamageMultiplier, 1.45f) && chargedRuntime.GetDashChargeStacks(soda) == 0,
                    "[SodaCan] 차징 공격 3스택 일괄 소모(1.45x) 실패", failures);

                soda.RemoveEffect(pm, 1);
                events.TriggerPlayerDashStarted();
                Check(chargedRuntime.GetDashChargeStacks(soda) == 0, "[SodaCan] Remove 후 이벤트 해제 실패", failures);

                // 주전자 차징 시간 감소 적용/해제 검사
                var kettle = new ChargedAttackDamageEffect { bonusDamageRatio = 0.12f, bonusDamageRatioPerLevel = 0.024f, flatChargeTimeReduction = 0.06f };
                kettle.ApplyEffect(pm, 3);
                Check(Mathf.Approximately(chargedRuntime.TotalChargedDamageBonus, 0.168f), "[BoilingKettle] Lv3 피해 +16.8% 실패", failures);
                kettle.RemoveEffect(pm, 3);
                Check(Mathf.Approximately(chargedRuntime.TotalChargedDamageBonus, 0f), "[BoilingKettle] Remove 후 잔류 보너스 있음", failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
                UnityEngine.Object.DestroyImmediate(tempPlayerData);
                UnityEngine.Object.DestroyImmediate(tempWeaponData);
            }

            report.AppendLine($"[ChargeAndRuntimeLifecycle] {(failures.Count == before ? "PASS" : "FAIL")}");
        }

        private static bool Check(bool condition, string message, List<string> failures, StringBuilder report = null)
        {
            if (!condition)
            {
                failures.Add(message);
                report?.AppendLine("FAIL: " + message);
            }
            return condition;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
        }
    }
}
