using System;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "ShadowBind_Skill", menuName = "Data/Skill/Shadow Bind")]
    public sealed class ShadowBindSkillData : SkillData
    {
        [Header("속박")]
        [Min(0.01f)] public float bindDuration = 2.5f;
        [Min(0f)] public float bindDurationPerLevel = 0.2f;
        public float GetBindDuration(int level) => bindDuration + bindDurationPerLevel * Mathf.Max(0, level - 1);

        public LayerMask targetLayers;

        [Header("속박 연출 (기존 필드 호환 유지)")]
        public ShadowBindVFX effectPrefab;
        public Sprite[] frames;
        [Tooltip("기존 바닥 이미지 참조입니다. 새 앞/뒤층 시트에서는 사용하지 않습니다.")]
        public Sprite groundSprite;
        [Min(1f)] public float framesPerSecond = 12f;

        [Header("속박 앞/뒤층 애니메이션")]
        public Sprite[] appearFrontFrames;
        public Sprite[] appearBackFrames;
        public Sprite[] holdFrontFrames;
        public Sprite[] holdBackFrames;
        public Sprite[] releaseFrontFrames;
        public Sprite[] releaseBackFrames;
        [Min(1f)] public float appearFps = 20f;
        [Min(1f)] public float holdFps = 10f;
        [Min(1f)] public float releaseFps = 12.5f;

        [Header("크기·위치")]
        [Tooltip("적의 실제 이미지 크기에 맞춘 뒤 적용하는 추가 크기 배율입니다.")]
        [Min(0.01f)] public float visualScale = 1f;
        [Tooltip("기준 이펙트 크기(유닛)입니다.")]
        public Vector2 nativeVisualSize = new Vector2(1.15f, 0.98f);
        [Tooltip("대상 이미지 하단 기준 월드 좌표 보정입니다.")]
        public Vector2 visualOffset = Vector2.zero;

        public bool HasValidFrames =>
            IsValidPair(appearFrontFrames, appearBackFrames) &&
            IsValidPair(holdFrontFrames, holdBackFrames) &&
            IsValidPair(releaseFrontFrames, releaseBackFrames);

        public float OpeningDuration =>
            (appearFrontFrames != null && appearFrontFrames.Length > 0 ? appearFrontFrames.Length : 5) /
            Mathf.Max(1f, appearFps);

        public float ReleaseDuration =>
            (releaseFrontFrames != null && releaseFrontFrames.Length > 0 ? releaseFrontFrames.Length : 6) /
            Mathf.Max(1f, releaseFps);

        private static bool IsValidPair(Sprite[] front, Sprite[] back)
        {
            return front != null && back != null &&
                front.Length > 0 && front.Length == back.Length &&
                Array.TrueForAll(front, frame => frame != null) &&
                Array.TrueForAll(back, frame => frame != null);
        }
    }
}
