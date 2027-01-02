using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Skills;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

namespace Nytherion.Editor
{
    public static class CursedRelicSetup
    {
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";

        [MenuItem("Tools/Nytherion/Relics/의식용 단검·그리모어·불길한 인형 설정")]
        public static void Apply()
        {
            RelicData dagger = GetRelic("CombatUtility/RitualDagger", "RitualDagger", "의식용 단검", "Ritual Dagger", "RitualDagger", Rarity.Epic);
            dagger.description_KR = "최대 체력 -20%. 적 처치당 공격력 +0.5%(최대 +50%, 레벨당 상한 +10%p), 생명력 흡수 +0.1%p(최대 +10%p, 레벨당 상한 +2.5%p).";
            dagger.description_EN = "Max Health -20%. Each kill grants +0.5% Attack (cap +50%, +10%p per level) and +0.1%p Lifesteal (cap +10%p, +2.5%p per level).";
            dagger.effectModules = new List<RelicEffectModule> { new RelicEffectModule { effects = new List<RelicEffectBase> {
                Stats(new StatModifier { stat = StatType.MaxHealth, value = -0.2f, isPercentage = true }),
                Growth(StatType.RangedDamage, 0.005f, 0.5f, 0.1f, true),
                Growth(StatType.Lifesteal, 0.001f, 0.1f, 0.025f, false) } } };

            RelicData grimoire = GetRelic("Mana/ManaGrimoire", "ManaGrimoire", "그리모어", "Grimoire", "ManaGrimoire", Rarity.Epic);
            grimoire.description_KR = "최대 마나 +30%, 스킬 피해 +35%(각 레벨당 +5%p). 스킬 쿨타임 +25%.";
            grimoire.description_EN = "Max Mana +30% and Skill Damage +35% (each +5%p per level). Skill Cooldown +25%.";
            grimoire.effectModules = new List<RelicEffectModule> { new RelicEffectModule { effects = new List<RelicEffectBase> { Stats(
                new StatModifier { stat = StatType.MaxMana, value = 0.3f, valuePerLevel = 0.05f, isPercentage = true },
                new StatModifier { stat = StatType.SkillDamage, value = 0.35f, valuePerLevel = 0.05f, isPercentage = true },
                new StatModifier { stat = StatType.SkillCooldown, value = 0.25f, isPercentage = true }) } } };

            RelicData doll = GetRelic("SkillRelics/OminousDoll", "OminousDoll", "불길한 인형", "Ominous Doll", "OminousDoll", Rarity.Rare);
            doll.description_KR = "허수아비 활성 중 공격력 +40%(레벨당 +5%p), 방어력 -5. 허수아비가 소멸하면 반경 2에 피해 60(레벨당 +15)의 폭발을 일으킵니다.";
            doll.description_EN = "While a decoy is active: Attack +40% (+5%p per level), Defense -5. On expiry or destruction, it explodes for 60 damage (+15 per level) within radius 2.";
            GameObject explosion = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Combat/VFX/ThermalShockExplosionVFX.prefab");
            Require(explosion != null, "폭발 연출 프리팹 누락");
            Require(explosion.GetComponent<Nytherion.GamePlay.Combat.ThermalShockExplosionVFX>() != null, "폭발 연출 수명 관리 컴포넌트");
            doll.effectModules = new List<RelicEffectModule> { new RelicEffectModule { effects = new List<RelicEffectBase> {
                new OminousDollEffect { explosionPrefab = explosion } } } };

            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            foreach (RelicData relic in new[] { dagger, grimoire, doll })
            {
                RelicInfluencePolicy.Normalize(relic);
                if (!database.allRelics.Contains(relic)) database.allRelics.Add(relic);
                Require(database.allRelics.Count(entry => entry != null && entry.relicName == relic.relicName) == 1, "유물 ID 중복");
                GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/" + relic.rarity + "_Relic.asset");
                if (!pool.items.Any(rate => rate.item == relic)) pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(pool);
                EditorUtility.SetDirty(relic);
                ManaRelicSetup.Localize(relic);
            }
            EditorUtility.SetDirty(database);
            var uiCollection = LocalizationEditorSettings.GetStringTableCollection(Nytherion.Core.Utils.LocalizationTables.UI);
            if (uiCollection != null)
            {
                foreach (var table in uiCollection.StringTables)
                {
                    bool english = table.LocaleIdentifier.Code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                    foreach (string key in new[] { "ui.stat.skillDamageMultiplier", "ui.stat.skillCooldownMultiplier" })
                    {
                        var translation = Localization.LocalizationTranslationCatalog.UIEntries[key];
                        string value = english ? translation.English : translation.Korean;
                        var entry = table.GetEntry(key) ?? table.AddEntry(key, value);
                        entry.Value = value;
                    }
                    EditorUtility.SetDirty(table);
                }
                EditorUtility.SetDirty(uiCollection.SharedData);
            }
            // 새 배율 필드를 기본 플레이어 에셋에도 직렬화합니다.
            EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<PlayerData>(Root + "Player/Palyer.asset"));
            AssetDatabase.SaveAssets();
        }

        private static RelicData GetRelic(string relative, string id, string korean, string english, string icon, Rarity rarity)
        {
            string path = Root + "Relics/" + relative + ".asset";
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = id;
                AssetDatabase.CreateAsset(relic, path);
            }
            relic.koreanName = korean;
            relic.englishName = english;
            relic.Image = ManaRelicSetup.ImportSprite(icon);
            relic.rarity = rarity;
            return relic;
        }

        private static StatRelicEffect Stats(params StatModifier[] values) => new StatRelicEffect { statModifiers = values.ToList() };
        private static KillCountGrowthStatRelicEffect Growth(StatType stat, float perKill, float cap, float capPerLevel, bool percentage) =>
            new KillCountGrowthStatRelicEffect { targetStat = stat, valuePerKill = perKill, maxBonusBase = cap, maxBonusPerLevel = capPerLevel, isPercentage = percentage };

        private static void Require(bool result, string message)
        { if (!result) throw new InvalidOperationException(message); }
    }
}
