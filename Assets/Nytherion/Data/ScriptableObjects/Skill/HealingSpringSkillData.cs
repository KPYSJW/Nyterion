using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "HealingSpring_Skill", menuName = "Data/Skill/치유의 샘")]
    public sealed class HealingSpringSkillData : SkillData
    {
        [Min(0.1f)] public float duration = 8f;
        [Tooltip("발밑에서 시전 이펙트와 샘을 위로 이동할 거리입니다. 원본 픽셀 기준입니다.")]
        public float spawnOffsetYPixels = 4f;
        [Tooltip("수면의 가로·세로 반경에 더할 여유 폭입니다. 원본 픽셀 기준입니다.")]
        [Min(0f)] public float healingPaddingPixels = 3f;
        [Tooltip("샘 중심 아래쪽의 세로 반경에만 추가할 원본 픽셀 수입니다.")]
        [Min(0f)] public float extraBottomPaddingPixels = 3f;
        [Tooltip("플레이어 충돌체 중심에서 회복 판정에 사용할 원의 반지름입니다. 월드 유닛 기준입니다.")]
        [Min(0f)] public float playerCheckRadius = 0.2f;
        [Min(1)] public int baseHealingPerSecond = 3;
        [Min(0)] public int healingPerLevel = 1;
        public Sprite[] frames;
        [Min(1f)] public float framesPerSecond = 12f;

        [Header("샘 생성 전 시전 이펙트")]
        public Sprite[] castFrames;
        [Min(1f)] public float castFramesPerSecond = 16f;

        [Header("플레이어 회복 이펙트")]
        public Sprite[] healingFrames;
        [Min(1f)] public float healingFramesPerSecond = 24f;

        public int GetHealingPerSecond(int level) =>
            baseHealingPerSecond + (Mathf.Clamp(level, 1, SkillState.MaxLevel) - 1) * healingPerLevel;
    }
}
