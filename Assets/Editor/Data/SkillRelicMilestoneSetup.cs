using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nytherion.Editor
{
    /// <summary>스킬 직접 보상을 해당 스킬 각인의 해금 보상으로 전환합니다.</summary>
    public static class SkillRelicMilestoneSetup
    {
        private const string DataRoot = "Assets/Nytherion/Data/ScriptableObjects/";

        [MenuItem("Tools/Nytherion/Progression/Convert Skill Rewards To Relic Unlocks")]
        public static void Apply()
        {
            var results = new List<string>();
            try
            {
                foreach (MilestoneData milestone in Find<MilestoneData>())
                {
                    if (milestone.rewards == null) continue;
                    bool changed = false;
                    foreach (RewardData reward in milestone.rewards)
                    {
                        if (reward != null && reward.rewardType == RewardType.RelicUnlock && reward.relicData != null)
                            EnsureRelicIcon(reward.relicData, milestone.icon);
                        if (reward == null || reward.rewardType != RewardType.Skill) continue;
                        if (reward.skillData == null || !reward.skillData.IsRuntimeAvailable)
                        {
                            results.Add("SKIP 기존 스킬 참조 없음 또는 비활성: " + milestone.name);
                            continue;
                        }

                        RelicData relic = GetOrCreateSkillRelic(reward.skillData);
                        Undo.RecordObject(milestone, "Convert Skill Milestone Reward");
                        reward.rewardType = RewardType.RelicUnlock;
                        reward.relicData = relic;
                        reward.skillData = null;
                        reward.amount = 1;
                        EnsureRelicIcon(relic, milestone.icon);
                        changed = true;
                        results.Add("CONVERT " + milestone.milestoneID + " -> " + relic.name);
                    }
                    if (changed) EditorUtility.SetDirty(milestone);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("[SkillRelicMilestoneSetup] " + string.Join("\n", results));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        public static RelicData GetOrCreateSkillRelic(SkillData skill)
        {
            RelicData relic = Find<RelicData>().FirstOrDefault(data => data.IsRuntimeAvailable &&
                data.effectModules != null && data.effectModules.Any(module => module != null &&
                    module.effects != null && module.effects.Any(effect => effect is GrantSkillEffect grant &&
                        grant.skillData == skill)));
            if (relic != null) return relic;

            relic = ScriptableObject.CreateInstance<RelicData>();
            relic.relicName = "Relic of " + skill.skillID;
            relic.koreanName = RelicDescriptionSetup.GetSkillRelicName(skill);
            relic.Image = skill.icon;
            RelicDescriptionSetup.GetSkillDescriptions(skill, out relic.description_KR, out relic.description_EN);
            relic.rarity = Rarity.Rare;
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = skill } } }
            };
            string path = AssetDatabase.GenerateUniqueAssetPath(DataRoot + "Relics/SkillRelics/Relic_" + skill.skillID + ".asset");
            AssetDatabase.CreateAsset(relic, path);
            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DataRoot + "Relics/RelicDatabase.asset");
            if (database == null) throw new InvalidOperationException("유물 데이터베이스 참조가 없습니다.");
            Undo.RecordObject(database, "Register Skill Relic");
            if (database.allRelics == null) database.allRelics = new List<RelicData>();
            database.allRelics.Add(relic);
            EditorUtility.SetDirty(database);
            return relic;
        }

        private static void EnsureRelicIcon(RelicData relic, Sprite previousIcon)
        {
            if (relic.Image != null) return;
            Sprite icon = previousIcon;
            foreach (RelicEffectModule module in relic.effectModules ?? new List<RelicEffectModule>())
            {
                if (module == null || module.effects == null) continue;
                foreach (RelicEffectBase effect in module.effects)
                {
                    if (!(effect is GrantSkillEffect grant) || grant.skillData == null) continue;
                    if (icon == null) icon = grant.skillData.icon;
                    if (icon == null && grant.skillData.skillPrefab != null)
                        icon = grant.skillData.skillPrefab.GetComponentInChildren<SpriteRenderer>(true)?.sprite;
                }
            }
            if (icon == null) return;
            Undo.RecordObject(relic, "Restore Skill Relic Icon");
            relic.Image = icon;
            EditorUtility.SetDirty(relic);
        }

        private static IEnumerable<T> Find<T>() where T : UnityEngine.Object => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid))).Where(asset => asset != null);

    }
}
