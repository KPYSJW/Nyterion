using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "ShadowBind_Skill", menuName = "Data/Skill/Shadow Bind")]
    public sealed class ShadowBindSkillData : SkillData
    {
        [Header("속박")]
        [Min(0.01f)] public float bindDuration = 2f;
        [Min(0f)] public float bindDurationPerLevel = 1f / 6f;
        public float GetBindDuration(int level) => bindDuration + bindDurationPerLevel * Mathf.Max(0, level - 1);

        public LayerMask targetLayers;

        [Header("속박 연출")]
        public ShadowBindVFX effectPrefab;
        public Sprite[] frames;
        [Tooltip("2~7프레임 동안 대상 뒤에 표시할 바닥 이미지입니다.")]
        public Sprite groundSprite;
        [Min(1f)] public float framesPerSecond = 12f;
        [Tooltip("적의 실제 이미지 크기에 맞춘 뒤 적용하는 추가 크기 배율입니다.")]
        [Min(0.01f)] public float visualScale = 1f;
        [Tooltip("투명 여백을 제외한 유지 프레임 크기입니다. 에셋 설정 도구에서 계산합니다.")]
        public Vector2 nativeVisualSize = Vector2.one;
        [Tooltip("대상 이미지 하단 기준 월드 좌표 보정입니다. Y가 음수면 아래로 이동합니다.")]
        public Vector2 visualOffset;

        public bool HasValidFrames => frames != null && frames.Length == 10 &&
            System.Array.TrueForAll(frames, frame => frame != null);
        public float OpeningDuration => 3f / Mathf.Max(1f, framesPerSecond);
    }
}
