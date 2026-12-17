using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "TidalWave_Skill", menuName = "Data/Skill/해일")]
    public sealed class TidalWaveSkillData : SkillData
    {
        [Header("해일")]
        public Sprite[] frames;
        [Min(1f)] public float framesPerSecond = 16f;
        [Tooltip("이 거리의 절반만큼 대상 왼쪽에서 시작합니다.")]
        [Min(0.1f)] public float travelDistance = 4f;
        [Tooltip("파도가 대상 중심을 지나 오른쪽으로 더 이동하는 거리입니다.")]
        [Min(0f)] public float rightOffset = 0.7f;
        [Tooltip("성검에 저장된 적 프레임별 원본 픽셀 경계를 공유합니다.")]
        public DivineSwordSkillData enemySpriteBoundsSource;
        public LayerMask wallLayers;
        public LayerMask targetLayers;

        public int GetWaveCount(int level) => Mathf.Clamp(level, 1, SkillState.MaxLevel);
    }
}
