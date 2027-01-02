using System;
using Nytherion.Core.Enums;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 정령의 인도 투사체 전용 "흩날리는 잎" 꼬리입니다.
    /// PixelTrailPieces 공용 풀에 잎 조각을 남겨 투사체 반환 뒤에도 끝까지 재생됩니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpiritsGuidanceLeafTrail : MonoBehaviour
    {
        [Serializable]
        public sealed class TierLeafSet
        {
            public Sprite[] greenFrames;
            public Sprite[] violetFrames;
            public Sprite[] amberFrames;

            public Sprite[] GetColorFrames(int colorIndex)
            {
                switch (colorIndex)
                {
                    case 0: return greenFrames;
                    case 1: return violetFrames;
                    case 2: return amberFrames;
                    default: return greenFrames;
                }
            }
        }

        private const float StartDistance = 0.15f;
        private const float BackOffset = 0.2f;
        private const float ForwardDriftSpeed = 0.9f;
        private const float SideSpeedMin = 0.3f;
        private const float SideSpeedMax = 0.8f;
        private const float DownwardGravity = 1.0f;
        private const float LifetimeMin = 0.30f;
        private const float LifetimeMax = 0.46f;
        private const float LeafScale = 0.8f;
        private const float SpacingJitterMin = 0.8f;
        private const float SpacingJitterMax = 1.2f;
        private const float MaxStep = 4f;

        private static readonly float[] SpacingByRarity = { 0.34f, 0.31f, 0.28f, 0.26f, 0.24f };
        private static int nextSeedCounter = 1;

        [Header("등급별 잎 스프라이트 (Common ~ Legendary, 각 Green/Violet/Amber 6프레임)")]
        [SerializeField] private TierLeafSet[] tierLeafSets = new TierLeafSet[5];

        private System.Random random;
        private SpriteRenderer sourceRenderer;
        private readonly ProjectileTrailPath path = new ProjectileTrailPath();

        private int currentVariant = -1;
        private Rarity currentRarity = Rarity.Common;
        private Sprite[] activeFrames;

        private Vector3 lastPosition;
        private bool hasPosition;
        private float totalTravelled;
        private float nextSpawnDistance = StartDistance;

        public int CurrentVariant => currentVariant;
        public Rarity CurrentRarity => currentRarity;
        public Sprite[] ActiveFrames => activeFrames;

        public static float GetBaseSpacing(Rarity rarity)
        {
            int idx = Mathf.Clamp((int)rarity, 0, SpacingByRarity.Length - 1);
            return SpacingByRarity[idx];
        }

        private void Awake()
        {
            sourceRenderer = GetComponent<SpriteRenderer>();
            EnsureRandom();
        }

        private void EnsureRandom()
        {
            if (random == null)
            {
                random = new System.Random(unchecked(Environment.TickCount * 31 + nextSeedCounter++ * 7919));
            }
        }

        private void OnEnable()
        {
            ResetMotionState();
        }

        public void SetVariant(int variantIndex, Rarity rarity)
        {
            EnsureRandom();
            if (sourceRenderer == null) sourceRenderer = GetComponent<SpriteRenderer>();
            currentVariant = variantIndex;
            currentRarity = rarity;
            activeFrames = ResolveFrames(rarity, variantIndex);
            ResetMotionState();
        }

        public Sprite[] ResolveFrames(Rarity rarity, int variantIndex)
        {
            if (tierLeafSets == null || tierLeafSets.Length == 0 || variantIndex < 0) return null;
            int tierIdx = Mathf.Clamp((int)rarity, 0, tierLeafSets.Length - 1);
            TierLeafSet set = tierLeafSets[tierIdx];
            if (set == null) return null;
            Sprite[] frames = set.GetColorFrames(variantIndex % 3);
            if (frames == null || frames.Length == 0) return null;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] == null) return null;
            }
            return frames;
        }

        private void ResetMotionState()
        {
            hasPosition = false;
            totalTravelled = 0f;
            nextSpawnDistance = StartDistance;
            path.Reset(transform.position);
        }

        private void LateUpdate()
        {
            Step(transform.position);
        }

        /// <summary>현재 위치까지의 이동 거리를 반영해 잎 조각을 생성합니다.</summary>
        public int Step(Vector3 currentPosition)
        {
            if (activeFrames == null || activeFrames.Length == 0) return 0;
            if (sourceRenderer == null) sourceRenderer = GetComponent<SpriteRenderer>();
            if (sourceRenderer == null) return 0;
            EnsureRandom();

            if (!hasPosition)
            {
                lastPosition = currentPosition;
                path.Reset(currentPosition);
                hasPosition = true;
                return 0;
            }

            Vector3 delta = currentPosition - lastPosition;
            float distance = delta.magnitude;
            if (distance < 0.0001f) return 0;

            if (distance > MaxStep)
            {
                lastPosition = currentPosition;
                path.Reset(currentPosition);
                return 0;
            }

            path.Record(currentPosition);
            Vector3 stepForward = delta / distance;
            float baseSpacing = GetBaseSpacing(currentRarity);
            float maxLateral = currentRarity == Rarity.Legendary ? 0.2f : 0.1f;

            int spawned = 0;
            PixelTrailPieces pool = PixelTrailPieces.GetSharedSpriteHost(gameObject.scene);

            while (totalTravelled + distance >= nextSpawnDistance)
            {
                float alongStep = nextSpawnDistance - totalTravelled;
                float t = Mathf.Clamp01(alongStep / distance);
                Vector3 samplePos = Vector3.Lerp(lastPosition, currentPosition, t);

                // 투사체 중심 기준 0.2유닛 뒤 경로 위에서 생성 (곡선/도탄 시 경로 추적)
                float distBehindCurrent = (distance - alongStep) + BackOffset;
                Vector2 spawnXY;
                Vector2 forward2D;
                if (path.IsCurved(distBehindCurrent))
                {
                    spawnXY = path.Sample(distBehindCurrent, out forward2D);
                }
                else
                {
                    forward2D = new Vector2(stepForward.x, stepForward.y);
                    spawnXY = new Vector2(samplePos.x, samplePos.y) - forward2D * BackOffset;
                }

                Vector2 side2D = new Vector2(-forward2D.y, forward2D.x);
                float sideSign = random.Next(2) == 0 ? -1f : 1f;
                float lateralOffset = NextRange(0f, maxLateral);
                float sideSpeed = NextRange(SideSpeedMin, SideSpeedMax);
                float lifetime = NextRange(LifetimeMin, LifetimeMax);
                float rotation = random.Next(4) * 90f;

                Vector3 spawnPos = new Vector3(
                    spawnXY.x + side2D.x * (sideSign * lateralOffset),
                    spawnXY.y + side2D.y * (sideSign * lateralOffset),
                    currentPosition.z);
                Vector3 velocity = new Vector3(
                    forward2D.x * ForwardDriftSpeed + side2D.x * (sideSign * sideSpeed),
                    forward2D.y * ForwardDriftSpeed + side2D.y * (sideSign * sideSpeed),
                    0f);

                pool.AddSprite(spawnPos, velocity, DownwardGravity, LeafScale, rotation, lifetime, activeFrames, sourceRenderer);
                spawned++;

                nextSpawnDistance += baseSpacing * NextRange(SpacingJitterMin, SpacingJitterMax);
            }

            totalTravelled += distance;
            lastPosition = currentPosition;
            return spawned;
        }

        private float NextRange(float min, float max) => min + (max - min) * (float)random.NextDouble();
    }
}
