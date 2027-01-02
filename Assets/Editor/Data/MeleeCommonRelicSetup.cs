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
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    /// <summary>근접 공용 유물 5종을 근접 무기 조건부 StatRelicEffect로 복원·활성화하고 검증합니다.</summary>
    public static class MeleeCommonRelicSetup
    {
        private const string SimpleStatsFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/SimpleStats";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        private const string WeaponFolder = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const float FloatTolerance = 0.0005f;

        private static readonly string[] MeleeWeaponAssetNames =
        {
            "BattleStaff",
            "Gauntlet",
            "GreatSword",
            "Hammer",
            "Hatchet",
            "Katana",
            "Spear",
            "TigerPaw",
            "TwinDagger",
            "Whip"
        };

        private static readonly string[] RangedWeaponAssetNames =
        {
            "Afterglow",
            "Outlaw",
            "WhiteWing"
        };

        private sealed class ModifierSpec
        {
            public readonly StatType Stat;
            public readonly float Value;
            public readonly float ValuePerLevel;
            public readonly bool IsPercentage;

            public ModifierSpec(StatType stat, float value, float valuePerLevel, bool isPercentage)
            {
                Stat = stat;
                Value = value;
                ValuePerLevel = valuePerLevel;
                IsPercentage = isPercentage;
            }

            public StatModifier ToStatModifier()
            {
                return new StatModifier
                {
                    stat = Stat,
                    value = Value,
                    valuePerLevel = ValuePerLevel,
                    isPercentage = IsPercentage
                };
            }
        }

        private sealed class RelicSpec
        {
            public readonly string AssetName;
            public readonly string ExpectedRelicName;
            public readonly string KoreanName;
            public readonly string EnglishName;
            public readonly Rarity ExpectedRarity;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly ModifierSpec[] Modifiers;

            public string AssetPath => $"{SimpleStatsFolder}/{AssetName}.asset";

            public RelicSpec(
                string assetName,
                string expectedRelicName,
                string koreanName,
                string englishName,
                Rarity expectedRarity,
                string descriptionKr,
                string descriptionEn,
                params ModifierSpec[] modifiers)
            {
                AssetName = assetName;
                ExpectedRelicName = expectedRelicName;
                KoreanName = koreanName;
                EnglishName = englishName;
                ExpectedRarity = expectedRarity;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                Modifiers = modifiers;
            }

            public List<StatModifier> CreateStatModifiers()
            {
                var list = new List<StatModifier>(Modifiers.Length);
                for (int i = 0; i < Modifiers.Length; i++)
                {
                    list.Add(Modifiers[i].ToStatModifier());
                }
                return list;
            }
        }

        private static readonly RelicSpec[] Specs =
        {
            new RelicSpec(
                "LeatherBracelet",
                "Leather Bracelet",
                "가죽 팔찌",
                "Leather Bracelet",
                Rarity.Common,
                "[근접 무기 장착 시]\n• 공격력 +5% (레벨당 +1%)",
                "[Melee Weapon Equipped]\n• Attack Damage +5% (+1% / Lv)",
                new ModifierSpec(StatType.RangedDamage, 0.05f, 0.01f, true)),
            new RelicSpec(
                "SharpClaw",
                "Sharp Claw",
                "날카로운 발톱",
                "Sharp Claw",
                Rarity.Common,
                "[근접 무기 장착 시]\n• 공격력 +3% (레벨당 +0.6%)\n• 공격 속도 +5% (레벨당 +1%)",
                "[Melee Weapon Equipped]\n• Attack Damage +3% (+0.6% / Lv)\n• Attack Speed +5% (+1% / Lv)",
                new ModifierSpec(StatType.RangedDamage, 0.03f, 0.006f, true),
                new ModifierSpec(StatType.RangedSpeed, 0.05f, 0.01f, true)),
            new RelicSpec(
                "Meteorite",
                "Package",
                "택배 상자",
                "Package",
                Rarity.Uncommon,
                "[근접 무기 장착 시]\n• 공격 속도 +10% (레벨당 +2.5%)",
                "[Melee Weapon Equipped]\n• Attack Speed +10% (+2.5% / Lv)",
                new ModifierSpec(StatType.RangedSpeed, 0.10f, 0.025f, true)),
            new RelicSpec(
                "LeadenWeight",
                "Leaden Weight",
                "무게추",
                "Leaden Weight",
                Rarity.Uncommon,
                "[근접 무기 장착 시]\n• 공격력 +16% (레벨당 +3.2%)\n• 이동 속도 -0.3",
                "[Melee Weapon Equipped]\n• Attack Damage +16% (+3.2% / Lv)\n• Move Speed -0.3",
                new ModifierSpec(StatType.RangedDamage, 0.16f, 0.032f, true),
                new ModifierSpec(StatType.MoveSpeed, -0.3f, 0f, false)),
            new RelicSpec(
                "WyvernEmblem",
                "Wyvern Emblem",
                "비룡의 문양",
                "Wyvern Emblem",
                Rarity.Rare,
                "[근접 무기 장착 시]\n• 공격 속도 +15% (레벨당 +3%)",
                "[Melee Weapon Equipped]\n• Attack Speed +15% (+3% / Lv)",
                new ModifierSpec(StatType.RangedSpeed, 0.15f, 0.03f, true))
        };

        [MenuItem("Tools/Nytherion/Relics/Melee Common Relics/Apply")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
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
            bool localizationDirty = false;
            bool databaseDirty = false;
            var updatedNames = new List<string>();

            foreach (RelicSpec spec in Specs)
            {
                SimpleStatRelicData relic = AssetDatabase.LoadAssetAtPath<SimpleStatRelicData>(spec.AssetPath);
                if (relic == null)
                {
                    throw new InvalidOperationException("유물 에셋 누락 또는 SimpleStatRelicData 아님: " + spec.AssetPath);
                }

                if (relic.relicName != spec.ExpectedRelicName)
                {
                    throw new InvalidOperationException(
                        $"유물 저장 ID 불일치: {spec.AssetPath} (실제={relic.relicName}, 기대={spec.ExpectedRelicName})");
                }

                if (relic.rarity != spec.ExpectedRarity)
                {
                    throw new InvalidOperationException(
                        $"유물 등급 불일치: {spec.AssetPath} (실제={relic.rarity}, 기대={spec.ExpectedRarity})");
                }

                // relicName, GUID, 아이콘, 등급, 영향 칸, preserveCustomInfluenceZones, 세트 소속은 유지합니다.
                relic.koreanName = spec.KoreanName;
                relic.englishName = spec.EnglishName;
                relic.description_KR = spec.DescriptionKr;
                relic.description_EN = spec.DescriptionEn;
                relic.isDisabled = false;
                relic.saveOnly = false;

                // OnEnable/InitializeSimpleStats가 조건 없는 모듈을 생성하거나 덮어쓰지 않도록 simpleStatModifiers를 비웁니다.
                relic.simpleStatModifiers = new List<StatModifier>();
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule
                    {
                        condition = new MeleeWeaponCondition(),
                        effects = new List<RelicEffectBase>
                        {
                            new StatRelicEffect
                            {
                                statModifiers = spec.CreateStatModifiers()
                            }
                        }
                    }
                };

                EditorUtility.SetDirty(relic);

                int existingCount = database.allRelics.Count(r => r == relic);
                if (existingCount == 0)
                {
                    database.allRelics.Add(relic);
                    databaseDirty = true;
                }
                else if (existingCount > 1)
                {
                    bool keptFirst = false;
                    database.allRelics.RemoveAll(r =>
                    {
                        if (r != relic) return false;
                        if (!keptFirst)
                        {
                            keptFirst = true;
                            return false;
                        }
                        return true;
                    });
                    databaseDirty = true;
                }

                if (localizationCollection != null && UpdateLocalizationEntries(localizationCollection, relic))
                {
                    localizationDirty = true;
                }

                updatedNames.Add($"{relic.name}({relic.koreanName})");
            }

            if (databaseDirty)
            {
                EditorUtility.SetDirty(database);
            }

            if (localizationDirty && localizationCollection != null && localizationCollection.SharedData != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            string localizationStatus = localizationCollection == null
                ? "건너뜀 (StringTableCollection 없음)"
                : "갱신 완료";

            Debug.Log($"[MeleeCommonRelicSetup] 근접 공용 유물 {updatedNames.Count}종 적용 완료 (현지화: {localizationStatus})");
        }

        private static bool UpdateLocalizationEntries(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || collection.StringTables == null || relic == null) return false;
            string nameKey = LocalizationKeys.RelicName(relic.relicName);
            string descKey = LocalizationKeys.RelicDescription(relic.relicName);
            bool anyChanged = false;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                anyChanged |= UpsertEntry(table, nameKey, isKo ? relic.koreanName : relic.EnglishName);
                anyChanged |= UpsertEntry(table, descKey, isKo ? relic.description_KR : relic.description_EN);
            }

            return anyChanged;
        }

        private static bool UpsertEntry(StringTable table, string key, string value)
        {
            StringTableEntry existing = table.GetEntry(key);
            if (existing != null)
            {
                if (existing.Value == value) return false;
                existing.Value = value;
                EditorUtility.SetDirty(table);
                return true;
            }

            table.AddEntry(key, value);
            EditorUtility.SetDirty(table);
            return true;
        }

    }
}
