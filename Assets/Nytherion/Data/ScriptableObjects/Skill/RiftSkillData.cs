using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "Rift_Skill", menuName = "Data/Skill/Rift")]
    public sealed class RiftSkillData : SkillData
    {
        [Header("균열 연출")]
        public RiftSlash slashPrefab;
        public Sprite[] frames;
        [Min(1f)] public float framesPerSecond = 18f;
        [Min(0.01f)] public float visualScale = 1f;

        [Header("공격 판정")]
        [Tooltip("타격을 시작하는 프레임입니다. 0부터 세므로 1은 두 번째 프레임입니다.")]
        [Range(0, 8)] public int damageFrame = 1;
        [Tooltip("타격을 마치는 프레임입니다. 0부터 세므로 4는 다섯 번째 프레임입니다. 같은 적은 구간 전체에서 한 번만 타격합니다.")]
        [Range(0, 8)] public int damageEndFrame = 4;
        [Tooltip("프레임별 로컬 판정 사각형입니다. 비워 두면 hitOffset과 hitSize의 고정 판정을 사용합니다.")]
        public Rect[] frameHitRects;
        public LayerMask targetLayers;
        [Tooltip("지속 균열과 같은 기준 좌표계의 베기 판정 중심입니다.")]
        public Vector2 hitOffset = Vector2.zero;
        public Vector2 hitSize = new Vector2(1.2f, 2.9f);

        [Header("공격 후 지속 균열")]
        public Sprite[] fieldFrames;
        [Min(1f)] public float fieldFramesPerSecond = 12f;
        [Min(0.01f)] public float fieldVisualScale = 1f;
        [Min(0.01f)] public float fieldDuration = 4f;
        [Min(0.01f)] public float fieldTickInterval = 0.5f;
        [Min(0f)] public float fieldDamage = 20f;
        [Tooltip("투명 여백과 바깥의 작은 파편을 제외한 균열 본체 크기입니다. 연출과 함께 확대·회전됩니다.")]
        public Vector2 fieldHitSize = new Vector2(1f, 93f / 32f);

        [Header("균열 닫힘")]
        public Sprite[] closeFrames;
        [Min(1f)] public float closeFramesPerSecond = 1000f / 60f;

        [Header("지속 균열 타격 이펙트")]
        public RiftHitEffect hitEffectPrefab;
        public Sprite[] hitFrames;
        [Min(1f)] public float hitFramesPerSecond = 18f;
        [Min(0.01f)] public float hitVisualScale = 1f;
        [Tooltip("타격 이펙트 기본 크기를 적용할 적의 실제 그림 크기(월드 단위)입니다.")]
        [Min(0.01f)] public float hitReferenceBodySize = 0.934375f;
        [Tooltip("적 크기 증가를 완만하게 반영합니다. 기본값은 적 크기 4에서 이펙트를 3배로 키웁니다.")]
        [Range(0f, 1f)] public float hitBodySizeExponent = 0.79248125f;
        [Range(0f, 1f)] public float hitCenterChance = 1f;
        [Tooltip("적의 실화상 반폭·반높이에 대한 무작위 이동 비율입니다.")]
        [Range(0f, 1f)] public float hitOffsetRatio = 0f;

        public bool HasValidFrames => frames != null && frames.Length > 0 &&
            System.Array.TrueForAll(frames, frame => frame != null);
        public bool HasValidFieldFrames => fieldFrames != null && fieldFrames.Length > 0 &&
            System.Array.TrueForAll(fieldFrames, frame => frame != null);
        public bool HasValidCloseFrames => closeFrames != null && closeFrames.Length > 0 &&
            System.Array.TrueForAll(closeFrames, frame => frame != null);
        public bool HasValidHitFrames => hitFrames != null && hitFrames.Length > 0 &&
            System.Array.TrueForAll(hitFrames, frame => frame != null);
        public int LastFrameIndex => frames != null && frames.Length > 0 ? frames.Length - 1 : 0;
        public float Duration => (frames != null ? frames.Length : 0) / Mathf.Max(1f, framesPerSecond);
        public float CloseDuration => HasValidCloseFrames ? closeFrames.Length / Mathf.Max(1f, closeFramesPerSecond) : 0f;
        public float DamageDelay => Mathf.Clamp(damageFrame, 0, LastFrameIndex) / Mathf.Max(1f, framesPerSecond);
        public int LastDamageFrame => Mathf.Clamp(damageEndFrame, Mathf.Clamp(damageFrame, 0, LastFrameIndex), LastFrameIndex);
        public float DamageWindowEnd => (LastDamageFrame + 1f) / Mathf.Max(1f, framesPerSecond);
        public float GetHitBodySizeMultiplier(float bodySize) => Mathf.Pow(
            Mathf.Max(0.01f, bodySize) / Mathf.Max(0.01f, hitReferenceBodySize), Mathf.Clamp01(hitBodySizeExponent));

        public Rect GetHitRect(int frame) => frameHitRects != null && frame >= 0 && frame < frameHitRects.Length &&
            frameHitRects[frame].width > 0f && frameHitRects[frame].height > 0f
                ? frameHitRects[frame] : new Rect(hitOffset - hitSize * 0.5f, hitSize);
    }
}
