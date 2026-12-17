using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "ArmorBreak_Skill", menuName = "Data/Skill/방어 파괴")]
    public sealed class ArmorBreakSkillData : SkillData
    {
        public LayerMask targetLayers;
        [Min(0f)] public float damagePerLevel = 5f;
        [Min(0.1f)] public float duration = 5f;
        [Min(0f)] public float damageTakenBonus = 0.25f;

        [Header("교차 베기와 방패 파괴")]
        public Sprite[] attackFrames;
        public Sprite[] impactFrames;
        [Min(1f)] public float framesPerSecond = 20f;
        [Min(0.1f)] public float attackWidth = 2.5f;
        [Min(0.1f)] public float impactWidth = 1.6f;

        public float GetDamage(int level) => damage + damagePerLevel * Mathf.Max(0, level - 1);
    }
}
