using UnityEngine;
using System.Collections.Generic;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [System.Serializable]
    public struct ShieldBashSpriteOutline
    {
        public Sprite sprite;
        public Vector2[] points;
    }

    [CreateAssetMenu(fileName = "ShieldBash_Skill", menuName = "Data/Skill/Shield Bash")]
    public sealed class ShieldBashSkillData : SkillData
    {
        [Header("실드 배쉬")]
        public LayerMask targetLayers;
        public LayerMask obstacleLayers;
        [Min(0f)] public float shieldOffset = 0.65f;
        public Vector2 hitboxSize = new Vector2(0.4f, 1.3f);
        [Min(1f)] public float pushMultiplier = 1.1f;

        [Header("실드 연출")]
        [Tooltip("실드에서 돌진 방향으로 뻗는 빛 5프레임입니다.")]
        public Sprite[] bashFrames;
        [Tooltip("돌진 종료 위치에서 반대 방향으로 퍼지는 바닥 연기 5프레임입니다.")]
        public Sprite[] smokeFrames;
        public Sprite[] shieldFrames;
        [Min(1f)] public float framesPerSecond = 12f;
        [Min(0.01f)] public float visualScale = 0.85f;
        [HideInInspector] public ShieldBashSpriteOutline[] sourceOutlines;
        [System.NonSerialized] private ShieldBashSpriteOutline[] cachedOutlines;
        private readonly Dictionary<Sprite, Vector2[]> outlines = new Dictionary<Sprite, Vector2[]>();

        public bool TryGetOutline(Sprite sprite, out Vector2[] points)
        {
            if (!ReferenceEquals(cachedOutlines, sourceOutlines))
            {
                cachedOutlines = sourceOutlines;
                outlines.Clear();
                if (sourceOutlines != null)
                    foreach (ShieldBashSpriteOutline entry in sourceOutlines)
                        if (entry.sprite != null && entry.points != null && entry.points.Length > 0)
                            outlines[entry.sprite] = entry.points;
            }
            points = null;
            return sprite != null && outlines.TryGetValue(sprite, out points);
        }

        public float OpeningDuration => 3f / Mathf.Max(1f, framesPerSecond);
        public float DashDuration => 2f / Mathf.Max(1f, framesPerSecond);
        public float Duration => 10f / Mathf.Max(1f, framesPerSecond);
        public bool HasValidFrames => Valid(bashFrames, 5) && Valid(smokeFrames, 5) && Valid(shieldFrames, 7);
        private static bool Valid(Sprite[] frames, int count) => frames != null && frames.Length == count &&
            System.Array.TrueForAll(frames, frame => frame != null);
    }
}
