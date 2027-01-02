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
    public static class BuildRelicsSetup
    {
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

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
        }
    }
}
