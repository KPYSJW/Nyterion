using UnityEngine;
using System.Collections.Generic;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [System.Serializable]
    public struct DivineSwordSpriteBounds
    {
        public Sprite sprite;
        public Bounds bounds;
    }

    [CreateAssetMenu(fileName = "DivineSword_Skill", menuName = "Data/Skill/Divine Sword")]
    public sealed class DivineSwordSkillData : SkillData
    {
        public Sprite[] frames;
        public Sprite impactSprite;
        [Tooltip("검의 3~6프레임에 순서대로 표시하는 타격 이펙트입니다.")]
        public Sprite[] impactFrames;
        [Header("적중 이펙트")]
        public Sprite[] hitFrames;
        [Min(1f)] public float hitFps = 12f;
        [Min(0.01f)] public float hitVisualScale = 0.5f;
        [Min(1f)] public float framesPerSecond = 12f;
        [Min(0.01f)] public float visualScale = 0.5f;
        [Range(0f, 80f)] public float sideAngle = 30f;
        [Tooltip("검의 낙하 방향으로 더 멀리 떨어져 시작하는 월드 거리입니다.")]
        [Min(0f)] public float fallDistance = 2f;
        [Min(0.01f)] public float impactRadius = 1.25f;
        [HideInInspector] public float impactBottomOffset;
        [HideInInspector] public DivineSwordSpriteBounds[] sourceSpriteBounds;
        [System.NonSerialized] private DivineSwordSpriteBounds[] cachedSourceBounds;
        private readonly Dictionary<Sprite, Bounds> visibleBounds = new Dictionary<Sprite, Bounds>();
        [Min(0f)] public float damagePerLevel = 3f;
        public LayerMask targetLayers;

        [Header("지속형 자동 타격")]
        [Min(0.01f)] public float duration = 20f;
        [Min(0.01f)] public float strikeInterval = 4f;
        [HideInInspector] public float targetRadius = 6f;
        [Header("시전 및 유지 이펙트")]
        public Sprite[] activationFrames;
        public Sprite[] haloFrames;
        [Min(1f)] public float activationFps = 12f;
        [Min(1f)] public float haloFps = 12f;
        [Min(0.01f)] public float activationScale = 1f;
        [Min(0.01f)] public float haloScale = 0.75f;
        [Min(0f)] public float haloHeight = 0.2f;

        public bool HasValidCastFrames => activationFrames != null && activationFrames.Length == 10 &&
            System.Array.TrueForAll(activationFrames, frame => frame != null) &&
            haloFrames != null && haloFrames.Length == 8 && System.Array.TrueForAll(haloFrames, frame => frame != null);

        public bool HasValidHitFrames => hitFrames != null && hitFrames.Length == 6 &&
            System.Array.TrueForAll(hitFrames, frame => frame != null);

        public bool HasValidFrames => frames != null && frames.Length == 8 &&
            System.Array.TrueForAll(frames, frame => frame != null) &&
            impactFrames != null && impactFrames.Length == 4 &&
            System.Array.TrueForAll(impactFrames, frame => frame != null);
        public float GetDamage(int level) => Mathf.Max(0f, damage + damagePerLevel * Mathf.Max(0, level - 1));
        public int GetTargetCount(float extraProjectiles) => 1 + Mathf.Max(0, Mathf.FloorToInt(extraProjectiles));

        public bool TryGetSourceSpriteBounds(Sprite sprite, out Bounds bounds)
        {
            if (!ReferenceEquals(cachedSourceBounds, sourceSpriteBounds))
            {
                visibleBounds.Clear();
                cachedSourceBounds = sourceSpriteBounds;
                if (sourceSpriteBounds != null)
                    foreach (DivineSwordSpriteBounds entry in sourceSpriteBounds)
                        if (entry.sprite != null) visibleBounds[entry.sprite] = entry.bounds;
            }
            bounds = default;
            return sprite != null && visibleBounds.TryGetValue(sprite, out bounds);
        }
    }
}
