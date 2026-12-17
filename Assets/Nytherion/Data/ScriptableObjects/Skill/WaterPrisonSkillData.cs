using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "WaterPrison_Skill", menuName = "Data/Skill/물감옥")]
    public sealed class WaterPrisonSkillData : SkillData
    {
        public const float Duration = 2f;
        public LayerMask targetLayers;
        public Sprite[] frames;
        public Sprite[] burstFrames;
        [Min(1f)] public float burstFramesPerSecond = 18f;
        [Min(0f)] public float liftHeight = 0.3f;
    }
}
