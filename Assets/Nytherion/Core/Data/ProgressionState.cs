using System.Collections.Generic;
using Nytherion.Core.Enums;

namespace Nytherion.Core.Data
{
    [System.Serializable]
    public class MilestoneProgressEntry
    {
        public string milestoneID;
        public int currentValue;
    }

    [System.Serializable]
    public class ProgressionState
    {
        public List<string> unlockedSkills = new List<string>();

        public List<string> completedMilestones = new List<string>();

        public List<MilestoneProgressEntry> activeProgresses = new List<MilestoneProgressEntry>();

        public List<string> unlockedProjectiles = new List<string>();

        public int runSkillUseCount;

        public string runFirstKillWeaponId = "";

        public bool runWeaponChanged;
    }
}
