using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "CrossSlash_Skill", menuName = "Data/Skill/교차 베기")]
    public sealed class CrossSlashSkillData : SkillData
    {
        [Min(0f)] public float damagePerLevel = 3f;
        public Sprite[] attackFrames;
        public Sprite[] impactFrames;
        [Min(1f)] public float framesPerSecond = 16f;
        [Min(0.1f)] public float attackWidth = 1.875f;
        [Min(0.1f)] public float impactWidth = 2f;
        [Tooltip("베기 시작부터 두 번째 타격까지의 프레임 간격")]
        [Min(1)] public int secondHitDelayFrames = 2;
        [Tooltip("대상 중심에서 각 타격 이펙트까지의 좌우 거리")]
        [Min(0f)] public float impactOffset = 0.15f;
        [Tooltip("두 타격 이펙트의 세로 위치입니다. 음수일수록 아래로 이동합니다.")]
        public float impactOffsetY = -0.15f;

        public float GetDamage(int level) => damage + damagePerLevel * Mathf.Max(0, level - 1);
    }
}
