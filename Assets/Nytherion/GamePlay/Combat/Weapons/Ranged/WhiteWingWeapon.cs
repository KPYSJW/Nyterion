using System;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Combat.Weapons
{
    public class WhiteWingWeapon : ChargeableRangedWeapon
    {
        [Serializable]
        public struct DrawSpriteSet
        {
            public Sprite released;
            public Sprite drawing;
            public Sprite fullDraw;
        }

        public const float BaseIntervalThreshold = 0.3f;
        public const float ReleasePhaseEnd = 0.10f;
        public const float DrawingPhaseEnd = 0.17f;
        public const float FastReleaseRatio = 0.33f;
        public const float FastDrawingRatio = 0.57f;

        [Header("WhiteWing Charge Settings")]
        [SerializeField, Min(2)] private int minimumChargedArrowCount = 3;
        [SerializeField, Min(2)] private int maximumChargedArrowCount = 5;
        [SerializeField, Min(0f)] private float minimumSpreadAngle = 20f;
        [SerializeField, Min(0f)] private float maximumSpreadAngle = 45f;
        [SerializeField, Min(1f)] private float maximumDamageMultiplier = 2f;

        [Header("WhiteWing Draw & Recoil Settings")]
        [SerializeField] private DrawSpriteSet[] rarityDrawSprites = new DrawSpriteSet[5];
        [SerializeField] private Transform visualTransform;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField, Min(0f)] private float recoilDistance = 0.07f;
        [SerializeField, Min(0.01f)] private float recoilReturnDuration = 0.1f;

        private Vector3 visualRestLocalPosition;
        private bool hasVisualRestPosition;
        private bool hasFired;
        private float lastShotTime = float.NegativeInfinity;

        public Transform VisualTransform => visualTransform;
        public SpriteRenderer VisualRenderer => visualRenderer;
        public float RecoilDistance => recoilDistance;
        public float RecoilReturnDuration => recoilReturnDuration;

        protected override void Awake()
        {
            base.Awake();
            EnsureVisualReferences();
            CacheVisualRestPose();
        }

        public override void Initialize(WeaponData data)
        {
            base.Initialize(data);
            EnsureVisualReferences();
            CacheVisualRestPose();
            ResetVisualState();
        }

        protected override void FireChargedAttack(Vector2 direction, float chargePercent)
        {
            bool isChargedAttack = IsChargingEnabled() && chargePercent > 0f;
            if (!isChargedAttack)
            {
                FireProjectiles(direction, 1);
            }
            else
            {
                float normalizedCharge = Mathf.Clamp01(chargePercent);
                int minArrowCount = Mathf.Max(2, minimumChargedArrowCount);
                int maxArrowCount = Mathf.Max(minArrowCount, maximumChargedArrowCount);
                int arrowCount = Mathf.RoundToInt(Mathf.Lerp(minArrowCount, maxArrowCount, normalizedCharge));
                float spreadAngle = Mathf.Lerp(minimumSpreadAngle, maximumSpreadAngle, normalizedCharge);
                float chargeDamageMultiplier = Mathf.Lerp(1f, maximumDamageMultiplier, normalizedCharge);

                FireProjectiles(
                    direction,
                    arrowCount,
                    spreadAngle,
                    normalizedCharge,
                    chargeDamageMultiplier);
            }

            TriggerDrawAndRecoil(Time.time);
        }

        /// <summary>발사 직후 시위 풀림과 시각 밀림을 시작합니다.</summary>
        public void TriggerDrawAndRecoil(float shotTime)
        {
            hasFired = true;
            lastShotTime = shotTime;
            ApplyVisualForElapsed(0f, EffectiveCooldown, IsCharging);
        }

        /// <summary>마지막 발사 후 경과 시간과 실제 공격 간격으로 시위 장면 번호(0/1/2)를 계산합니다.</summary>
        public static int EvaluateDrawFrameIndex(float timeSinceShot, float effectiveInterval, bool charging)
        {
            if (charging)
            {
                return 2;
            }

            if (timeSinceShot < 0f)
            {
                return 2;
            }

            float releaseEnd;
            float drawEnd;
            if (effectiveInterval > 0f && effectiveInterval < BaseIntervalThreshold)
            {
                releaseEnd = effectiveInterval * FastReleaseRatio;
                drawEnd = effectiveInterval * FastDrawingRatio;
            }
            else
            {
                releaseEnd = ReleasePhaseEnd;
                drawEnd = DrawingPhaseEnd;
            }

            if (timeSinceShot < releaseEnd)
            {
                return 0;
            }

            if (timeSinceShot < drawEnd)
            {
                return 1;
            }

            return 2;
        }

        /// <summary>발사 후 경과 시간에 따른 월드 단위 밀림 거리를 계산합니다.</summary>
        public float EvaluateRecoilWorldDistance(float timeSinceShot)
        {
            if (timeSinceShot < 0f || recoilDistance <= 0f || recoilReturnDuration <= 0f)
            {
                return 0f;
            }

            float progress = Mathf.Clamp01(timeSinceShot / recoilReturnDuration);
            return Mathf.Lerp(recoilDistance, 0f, progress);
        }

        /// <summary>지정 경과 시간·공격 간격·차징 상태에 맞춰 스프라이트와 시각 오프셋을 갱신합니다.</summary>
        public void ApplyVisualForElapsed(float timeSinceShot, float effectiveInterval, bool charging)
        {
            EnsureVisualReferences();
            if (!hasVisualRestPosition)
            {
                CacheVisualRestPose();
            }

            int frameIndex = hasFired
                ? EvaluateDrawFrameIndex(timeSinceShot, effectiveInterval, charging)
                : 2;

            if (visualRenderer != null)
            {
                Sprite targetSprite = ResolveDrawSprite(frameIndex);
                if (targetSprite != null)
                {
                    visualRenderer.sprite = targetSprite;
                }
            }

            if (visualTransform != null && visualTransform != transform)
            {
                float worldRecoil = hasFired ? EvaluateRecoilWorldDistance(timeSinceShot) : 0f;
                float scaleX = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
                visualTransform.localPosition = visualRestLocalPosition + new Vector3(-worldRecoil / scaleX, 0f, 0f);
            }
        }

        private void LateUpdate()
        {
            float elapsed = hasFired ? Mathf.Max(0f, Time.time - lastShotTime) : -1f;
            ApplyVisualForElapsed(elapsed, EffectiveCooldown, IsCharging);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ResetVisualState();
        }

        public void ResetVisualState()
        {
            hasFired = false;
            lastShotTime = float.NegativeInfinity;

            EnsureVisualReferences();
            if (visualTransform != null && visualTransform != transform && hasVisualRestPosition)
            {
                visualTransform.localPosition = visualRestLocalPosition;
            }

            if (visualRenderer != null)
            {
                Sprite idle = ResolveDrawSprite(2);
                if (idle != null)
                {
                    visualRenderer.sprite = idle;
                }
            }
        }

        public Sprite ResolveDrawSprite(int frameIndex)
        {
            int rarityIndex = weaponData != null ? (int)weaponData.rarity : 0;
            if (rarityDrawSprites != null && rarityDrawSprites.Length > 0)
            {
                int clamped = Mathf.Clamp(rarityIndex, 0, rarityDrawSprites.Length - 1);
                DrawSpriteSet set = rarityDrawSprites[clamped];
                Sprite chosen = frameIndex switch
                {
                    0 => set.released,
                    1 => set.drawing,
                    _ => set.fullDraw
                };
                if (chosen != null)
                {
                    return chosen;
                }
            }

            return weaponData != null ? weaponData.weaponSprite : null;
        }

        private void EnsureVisualReferences()
        {
            if (visualTransform == null)
            {
                Transform child = transform.Find("Visual");
                if (child != null)
                {
                    visualTransform = child;
                }
            }

            if (visualRenderer == null)
            {
                if (visualTransform != null)
                {
                    visualRenderer = visualTransform.GetComponent<SpriteRenderer>();
                }
                if (visualRenderer == null)
                {
                    visualRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }
        }

        private void CacheVisualRestPose()
        {
            if (visualTransform != null && visualTransform != transform)
            {
                visualRestLocalPosition = visualTransform.localPosition;
                hasVisualRestPosition = true;
            }
        }
    }
}
