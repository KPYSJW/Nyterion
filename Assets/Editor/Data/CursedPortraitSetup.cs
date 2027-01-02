using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    public static class CursedPortraitSetup
    {
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";

        [MenuItem("Tools/Nytherion/Relics/망령의 초상화 설정")]
        public static void Apply()
        {
            const string path = Root + "Relics/CombatUtility/CursedPortrait.asset";
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "CursedPortrait";
                AssetDatabase.CreateAsset(relic, path);
            }
            relic.koreanName = "망령의 초상화";
            relic.englishName = "Cursed Portrait";
            relic.Image = ManaRelicSetup.ImportSprite("CursedPortrait");
            relic.rarity = Rarity.Rare;
            relic.description_KR = "최대 체력 -15%. 적을 직접 타격하면 마나 2 회복(레벨당 +0.5). 지속 피해와 연쇄 피해는 발동하지 않습니다.";
            relic.description_EN = "Max Health -15%. Direct hits on enemies restore 2 Mana (+0.5 per level). Damage over time and chain damage do not trigger this effect.";
            relic.effectModules = new List<RelicEffectModule> { new RelicEffectModule { effects = new List<RelicEffectBase> {
                new StatRelicEffect { statModifiers = new List<StatModifier> {
                    new StatModifier { stat = StatType.MaxHealth, value = -0.15f, isPercentage = true } } },
                new ManaOnHitEffect() } } };
            RelicInfluencePolicy.Normalize(relic);
            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!database.allRelics.Contains(relic)) database.allRelics.Add(relic);
            Require(database.allRelics.Count(entry => entry != null && entry.relicName == relic.relicName) == 1, "유물 ID 중복");
            GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/Rare_Relic.asset");
            if (!pool.items.Any(rate => rate.item == relic)) pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
            ManaRelicSetup.Localize(relic);
            foreach (UnityEngine.Object asset in new UnityEngine.Object[] { relic, database, pool }) EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
