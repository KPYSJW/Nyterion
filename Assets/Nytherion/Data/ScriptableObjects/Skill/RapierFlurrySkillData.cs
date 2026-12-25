using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "RapierFlurry_Skill", menuName = "Data/Skill/연속 찌르기")]
    public sealed class RapierFlurrySkillData : SkillData
    {
        [Header("연속 찌르기")]
        public Sprite[] frames;
        [Min(1f)] public float framesPerSecond = 20f;
        [Min(0f)] public float forwardOffset = 0.35f;
        [Range(1f, 180f)] public float sectorAngle = 40f;
        [Min(0f)] public float damagePerLevel = 4f;
        public LayerMask targetLayers;

        [Header("강화 연속 찌르기")]
        [Range(2, SkillState.MaxLevel)] public int enhancedLevel = 5;
        public Sprite[] enhancedFrames;

        [Header("기본 타격 이펙트")]
        public Sprite[] basicImpactFrames;
        [Min(1f)] public float basicImpactFramesPerSecond = 24f;
        [Min(0.01f)] public float basicImpactWidth = 0.6f;

        [Header("강화 타격 이펙트")]
        public Sprite[] impactFrames;
        [Min(1f)] public float impactFramesPerSecond = 40f;
        [Min(0.01f)] public float impactWidth = 0.95f;

        public bool IsEnhanced(int level, bool? debugOverride) => debugOverride ?? (level >= enhancedLevel);

        public float GetDamage(int level) => damage + damagePerLevel * Mathf.Max(0, level - 1);
    }
}
