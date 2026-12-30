using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.Core.Data;
using System.Collections.Generic;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Enemy;

namespace Nytherion.Data.ScriptableObjects.Progression
{
    [CreateAssetMenu(fileName = "NewMilestone", menuName = "Data/Progression/Milestone")]
    public class MilestoneData : ScriptableObject
    {
        [Header("Milestone Info")]
        public string milestoneID;
        public string title;
        public string conditionText;
        [TextArea(3, 5)]
        public string description;
        public string DisplayTitle => LocalizationText.Get(
            LocalizationTables.Progression,
            LocalizationKeys.MilestoneTitle(milestoneID),
            title,
            title);
        public string DisplayCondition
        {
            get
            {
                string fallback = string.IsNullOrEmpty(conditionText) ? description : conditionText;
                return LocalizationText.Get(
                    LocalizationTables.Progression,
                    LocalizationKeys.MilestoneCondition(milestoneID),
                    fallback,
                    fallback);
            }
        }
        public string Description => LocalizationText.Get(
            LocalizationTables.Progression,
            LocalizationKeys.MilestoneDescription(milestoneID),
            description,
            description);
        public Sprite icon;
        public Sprite DisplayIcon
        {
            get
            {
                if (rewards != null)
                {
                    foreach (RewardData reward in rewards)
                    {
                        if (reward != null &&
                            (reward.rewardType == RewardType.Relic || reward.rewardType == RewardType.RelicUnlock) &&
                            reward.relicData != null &&
                            reward.relicData.Image != null)
                        {
                            return reward.relicData.Image;
                        }
                    }
                }

                return icon;
            }
        }

        [Header("Progress Settings")]
        public ProgressionType progressionType;
        [Min(1)]
        public int targetValue = 1;
        [Tooltip("보스 처치 등 특정 적을 대상으로 하는 업적의 대상 EnemyData 참조")]
        public EnemyData targetEnemy;

        [Header("Prerequisites")]
        public MilestoneData[] requiredMilestones;

        [Header("Rewards")]
        public List<RewardData> rewards = new List<RewardData>();

        [Header("UI Layout")]
        [Min(0)]
        public int iconBottomPadding;
    }
}
