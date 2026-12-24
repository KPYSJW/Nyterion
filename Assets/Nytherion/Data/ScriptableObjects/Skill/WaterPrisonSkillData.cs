using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "WaterPrison_Skill", menuName = "Data/Skill/물감옥")]
    public sealed class WaterPrisonSkillData : SkillData
    {
        public const float Duration = 2f;
        [Min(0f)] public float durationPerLevel = 1f / 6f;
        public float GetDuration(int level) => Duration + durationPerLevel * Mathf.Max(0, level - 1);

        public LayerMask targetLayers;
        public Sprite[] frames;
        public Sprite[] burstFrames;
        [Min(1f)] public float burstFramesPerSecond = 18f;
        [Min(0f)] public float liftHeight = 0.3f;
    }
}
